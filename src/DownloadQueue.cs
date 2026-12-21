class Job {
 public Repo R;
 public Release L;
 public Pick P;
 public string EngineName="",Status="等待中",Location;
 public double Progress;
 public bool Pause,Done,Started,Held,Force,Automatic,Reused;
 public bool Halted=>Pause||Held;
 public bool Success=>Done&&Status=="下载成功";
 public bool Failed=>Done&&!Success&&!Stop.IsCancellationRequested;
 public string AssetKey=>Key(L,P.File);
 public readonly CancellationTokenSource Stop=new();
 public long Speed,SampleTime;
 long sampleBytes;
 public void Sample(long position){
  long now=Environment.TickCount64;
  if(SampleTime==0||position<sampleBytes){sampleBytes=position;SampleTime=now;Speed=0;}
  if(now-SampleTime<350)return;
  Speed=(position-sampleBytes)*1000/(now-SampleTime);sampleBytes=position;SampleTime=now;
 }
 public long Rate=>!Done&&!Halted&&Environment.TickCount64-SampleTime<3000?Speed:0;
 public string Phase=>Done?(Success?"已完成":Failed?"失败":"已取消"):
  Stop.IsCancellationRequested?"取消中":Pause?"已暂停":!Started||Held?"等待中":"下载中";
}
partial class Engine {
 internal readonly List<Job> Completed=new();
 internal IEnumerable<Job> Session=>Jobs.Concat(Completed);
 internal bool Accepting{get;private set;}
 internal int Downloaded;
 TaskCompletionSource signal=new(TaskCreationOptions.RunContinuationsAsynchronously);
 internal static string Stamp()=>DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
 void Append(Log log){
  Logs.Insert(0,log);
  if(Logs.Count>1500)Logs.RemoveRange(1500,Logs.Count-1500);
  Db.Save("logs",Logs);
 }
 internal void RecordJob(Job j,string title){
  var a=j.P.File;
  var detail=$"{j.P.Platform} · {j.L.tag_name} · {a.name} · {j.EngineName} · {(j.Done?j.Status:title)}";
  Append(new(Stamp(),j.R.Name,detail,j.L.html_url,"下载",j.R.Id,title,j.P.Platform,j.L.tag_name,
   a.name,j.AssetKey,j.EngineName,j.Location,a.size,(int)j.Progress,j.Failed));
 }
 void ArchiveCompleted(){
  Downloaded=0;
  Completed.AddRange(Jobs.Where(j=>j.Success));
  Jobs.RemoveAll(j=>j.Success);
 }
 internal void ClearCompleted(){Completed.Clear();Jobs.RemoveAll(j=>j.Success);Refresh();}
 internal bool InQueue(Repo r,Release l,Pick p)=>Jobs.Any(j=>!j.Done&&j.R.Id==r.Id&&j.AssetKey==Key(l,p.File));
 internal void Control(IEnumerable<Job> selected,bool? pause){
  foreach(var j in selected.Where(x=>!x.Done&&!x.Stop.IsCancellationRequested).ToArray()){
   if(pause==null)j.Stop.Cancel();
   else if(j.Pause!=pause){
    j.Pause=pause.Value;
    // A resumed transfer waits for a slot if another file took its place.
    j.Held=!j.Pause&&j.Started;
    j.Speed=j.SampleTime=0;
    RecordJob(j,j.Pause?"已暂停":"继续下载");
   }
  }
  signal.TrySetResult();Refresh();
 }
 void AddJobs(IEnumerable<Job> batch){
  foreach(var j in batch){
   if(InQueue(j.R,j.L,j.P))continue;
   Jobs.RemoveAll(old=>old.Done&&!old.Success&&old.R.Id==j.R.Id&&old.AssetKey==j.AssetKey);
   j.EngineName=C.UseAria?"aria2":"HttpClient";
   Jobs.Add(j);
   State[j.R.Id]="等待下载";
   RecordJob(j,"已加入队列");
  }
  signal.TrySetResult();
 }
 // UI and scheduler share the dispatcher. Only the owner of a drain closes the aria2 process.
 internal async Task Enqueue(IEnumerable<Job> selection){
  var batch=selection.ToArray();
  if(Accepting){AddJobs(batch);Refresh();return;}
  if(Busy)throw new InvalidOperationException("正在检查或整理文件，请稍后再试。");
  Busy=true;
  try{ArchiveCompleted();await Drain(batch);}
  finally{try{await CloseAria();}finally{Busy=false;Db.Save("state",State);Refresh();}}
 }
 async Task Drain(IEnumerable<Job> batch){
  AddJobs(batch);
  if(!Jobs.Any(j=>!j.Done))return;
  Accepting=true;
  var workers=new List<Task>();
  var started=new List<Job>();
  try{
   while(Jobs.Any(j=>!j.Done)){
    signal=new(TaskCreationOptions.RunContinuationsAsynchronously);
    foreach(var j in Jobs.Where(j=>!j.Started&&!j.Done&&j.Stop.IsCancellationRequested).ToArray()){
     j.Status="已取消";j.Done=true;RecordJob(j,j.Status);
    }
    int free=C.Parallel-Jobs.Count(j=>j.Started&&!j.Done&&!j.Halted);
    foreach(var j in Jobs.Where(j=>!j.Done&&!j.Pause&&!j.Stop.IsCancellationRequested&&(!j.Started||j.Held)).Take(free).ToArray()){
     j.Held=false;
     if(j.Started)continue;
     j.Started=true;started.Add(j);workers.Add(Work(j));
    }
    Refresh();
    if(!Jobs.Any(j=>!j.Done))break;
    await Task.WhenAny(workers.Append(signal.Task));
    foreach(var t in workers.Where(t=>t.IsCompleted).ToArray()){workers.Remove(t);await t;}
   }
   await Task.WhenAll(workers);
  }catch{
   // Never close a shared engine while another worker is writing to its partial file.
   Accepting=false;
   foreach(var j in Jobs.Where(j=>!j.Done))j.Stop.Cancel();
   try{await Task.WhenAll(workers);}catch{ /* Keep the original queue error. */ }
   foreach(var j in Jobs.Where(j=>!j.Done)){j.Status="已取消";j.Done=true;}
   throw;
  }finally{Accepting=false;}
  foreach(var group in started.GroupBy(j=>j.R.Id)){
   var first=group.First();
   if(C.Keep==0||!group.Any(j=>j.Automatic)||!group.All(j=>j.Success)||group.Select(j=>j.L.id).Distinct().Count()!=1)continue;
   if(Releases.TryGetValue(group.Key,out var latest)&&latest.id!=first.L.id)continue;
   try{
    var picks=Match(first.R,first.L);
    // Recheck every preferred package, including platforms completed before a retry.
    bool complete=picks.Count>0;
    foreach(var p in picks)if(!await Current(first.R,first.L,p,inspectOnly:true)){complete=false;break;}
    if(complete)await Clean(first.R,first.L.tag_name,picks.Select(p=>p.Platform).Distinct());
   }catch(Exception ex){Log(first.R.Name,"下载后清理失败 · "+ex.Message);}
  }
  foreach(var id in State.Where(x=>x.Value=="等待下载").Select(x=>x.Key).ToArray())
   State[id]="未全部完成";
 }
 async Task Work(Job j){
  var token=j.Stop.Token;
  try{
   await Task.Yield();
   j.Location=Target(j.R,j.L,j.P);
   for(int i=0;;i++){
    try{
     while(j.Halted)await Task.Delay(150,token);
     token.ThrowIfCancellationRequested();
     if(!j.Force&&await Current(j.R,j.L,j.P,ct:token))j.Reused=true;
     else {await Transfer(j);Downloaded++;}
     j.Location=Files.LastOrDefault(f=>f.Repo==j.R.Id&&f.Key==j.AssetKey&&File.Exists(f.Path))?.Path??j.Location;
     j.Status="下载成功";j.Progress=100;break;
    }catch(Exception)when(i<C.Retry&&!token.IsCancellationRequested){
     j.Status=$"重试 {i+1}/{C.Retry}";j.Speed=j.SampleTime=0;await Task.Delay(1500,token);
    }
   }
  }catch(Exception e){j.Status=token.IsCancellationRequested?"已取消":"失败 · "+e.Message;}
  finally{
   j.Done=true;j.Speed=0;
   RecordJob(j,j.Success?(j.Reused?"复用已有文件":"下载完成"):j.Failed?"下载失败":"已取消");
   if(!Jobs.Any(x=>!x.Done&&x.R.Id==j.R.Id)){
    bool failed=Jobs.Any(x=>x.R.Id==j.R.Id&&x.L.id==j.L.id&&!x.Success);
    bool remaining;
    try{remaining=Match(j.R,j.L).Any(p=>!Files.Any(f=>f.Repo==j.R.Id&&f.Key==Key(j.L,p.File)&&File.Exists(f.Path)&&C.Owns(j.R,f)));}
    catch(RegexMatchTimeoutException){remaining=true;}
    State[j.R.Id]=failed?"未全部完成":remaining?"有更新":"下载成功";
   }
  }
 }
}
