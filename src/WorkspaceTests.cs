using System.Windows.Media.Imaging;
using System.Windows.Automation;

partial class Desk {
 void DemoWorkspace(){
  E.LocalOnly=true;E.Db.Save("registered",true);C.Root=@".\Downloads";
  DateTime now=DateTime.Today.AddHours(16);
  int n=0;
  foreach(var (name,slug,target,phase) in new[]{
   ("Aurora Notes","aurora-notes","AW","有更新"),("Cloud Reader","cloud-reader","W","有更新"),
   ("Paper Music","paper-music","A","下载中"),("Moon Calendar","calendar","A","已是最新"),
   ("Orbit Player","orbit","W","下载中"),("Maple Studio","maple","W","失败"),
   ("Pocket Radio","radio","A","已暂停"),("Forest","forest","A","已是最新"),("North","north","W","已停用")}){
   int i=++n;
   var r=new Repo{Name=name,Id="example/"+slug,Enabled=phase!="已停用",Android=target.Contains('A')?1:0,Windows=target.Contains('W')?1:0};
   C.Repos.Add(r);
   string version=$"v{1+i%3}.{i}.4",previous=phase is "已是最新" or "已停用"?version:$"v{1+i%3}.{i}.3";
   string platform=r.Android>0?"Android":"Windows";
   var a=new Asset(i,slug+"-"+version+(platform=="Windows"?"-windows-x64.exe":"-arm64.apk"),(20+i)*1900100,"today",null,"");
   var release=new Release(i,version,"","",new[]{a});E.Releases[r.Id]=release;
   E.Files.Add(new(r.Id,platform,previous,"",Environment.ProcessPath,""));
   E.State[r.Id]=phase=="失败"?"未全部完成":phase;
   var j=new Job{R=r,L=release,P=new(platform,a),Started=true,EngineName="aria2",Progress=phase=="已是最新"?100:96-i*10,
    Done=phase is "已是最新" or "失败",Pause=phase=="已暂停",Location=Path.Combine("Downloads",platform,name,a.name),
    Status=phase switch{"已是最新"=>"下载成功","失败"=>"失败 · 请求超时，已保留下载进度",_=>phase}};
   if(phase is "已是最新" or "失败" or "下载中" or "已暂停")E.Jobs.Add(j);
   if(phase=="下载中"){j.Speed=1240000-i*100000;j.SampleTime=Environment.TickCount64;}
   if(phase is "已是最新" or "失败" or "已暂停")E.RecordJob(j,phase=="已是最新"?"下载完成":phase=="失败"?"下载失败":"已暂停");
   else E.Log(name,platform+" · "+previous+" → "+version,"","版本检查",r,phase=="已停用"?"已停用":"有更新");
   E.Logs[0]=E.Logs[0] with{Date=now.AddMinutes(-i*17).ToString("yyyy-MM-dd HH:mm:ss")};
  }
  E.Log("Cloud Reader","已识别独立目录中的安装包，跳过重复下载。",category:"文件管理",repo:C.Repos[1],title:"识别已有安装包");
  E.Logs[0]=E.Logs[0] with{Date=now.AddDays(-1).ToString("yyyy-MM-dd HH:mm:ss")};
  E.Logs.Sort((a,b)=>string.CompareOrdinal(b.Date,a.Date));
  foreach(int x in new[]{7,12,10,11,17,9,20,15,14,8,11,13,15,11,14,13,16,13,20,18,19,18,22})samples.Enqueue(x*80000L);
 }
 void CaptureWorkspace(string name){
  UpdateLayout();
  var view=(FrameworkElement)Content;
  var bitmap=new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
  var visual=new DrawingVisual();
  using(var canvas=visual.RenderOpen()){
   canvas.DrawRectangle(Background,null,new Rect(0,0,view.ActualWidth,view.ActualHeight));
   canvas.DrawRectangle(new VisualBrush(view),null,new Rect(0,0,view.ActualWidth,view.ActualHeight));
  }
  bitmap.Render(visual);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
  string dir=Path.Combine(AppContext.BaseDirectory,"preview");Directory.CreateDirectory(dir);
  using var stream=File.Create(Path.Combine(dir,name+".png"));encoder.Save(stream);
 }
 public void Screenshots(){
  DemoWorkspace();
  foreach(var (i,name) in new[]{(0,"library"),(1,"tasks"),(2,"history")}){
   Page(i);CaptureWorkspace(name);
  }
 }
 public async Task TestWorkspace(){
  var report=Path.Combine(AppContext.BaseDirectory,"workspace-tests.txt");File.WriteAllText(report,"");
  void Verify(bool result,string message){
   if(!result)throw new Exception(message);
   File.AppendAllText(report,message+"\n");
  }
  void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  void Filter(int k)=>Click(workTabs[k].Button);
  DemoWorkspace();
  foreach(bool dark in new[]{false,true}){
   C.Dark=dark;C.FollowSystem=false;
   foreach(int width in new[]{1100,880}){
    Width=width;Height=width==880?600:760;
    foreach(var (i,name) in new[]{(0,"library"),(1,"tasks"),(2,"history")}){
     Page(i);await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
     CaptureWorkspace((dark?"dark":"light")+width+name);
     Verify(body.ActualWidth<=scroll.ActualWidth+1&&workTabs.All(x=>x.Line.Visibility==Visibility.Collapsed||x.Line.TranslatePoint(new Point(x.Line.ActualWidth,0),settingsTop).X<settingsTop.ActualWidth+1),"Layout "+name+" "+width+" "+dark);
    }
   }
  }
  Page(0);Filter(1);Verify(workTabs[1].Line.BorderThickness.Bottom==3&&workTabs[1].Button.Content.ToString().EndsWith("2"),"Underline and available count");
  workSearch.Text="aurora";Verify(workTabs[1].Button.Content.ToString().EndsWith("1"),"Search slug");
  MigrationControls<ComboBox>(settingsTop).Single().SelectedIndex=2;
  Verify(platform==2,"Platform selector");
  ResetLibrary();Page(1);Filter(4);Verify(meters.Count==0&&workTabs[4].Button.Content.ToString().EndsWith("1"),"Only errors");
  Filter(0);Verify(meters.Count==3,"Active meters");
  var failed=E.Jobs.Single(j=>j.Failed);
  ForRepo(failed.R);Verify(ShownLogs().Count()==1&&ShownLogs().First().AssetKey==failed.AssetKey,"Repository history and asset identity");
  Click(MigrationControls<Button>(body).First(b=>AutomationProperties.GetName(b).StartsWith("展开详情")));
  Verify(expanded.Count==1,"Details expand");CaptureWorkspace("expanded");
  workSearch.Text="不存在的软件";Verify(!ShownLogs().Any(),"Empty history");workSearch.Clear();
  Filter(4);Verify(ShownLogs().Count()==1,"Error category");
  var old=JsonSerializer.Deserialize<Log>("""{"Date":"2026-01-01 08:00:00","Name":"Demo","Message":"v1 · aria2 · file.exe · 下载成功","Url":""}""");
  Verify(LogKind(old)=="下载"&&Csv(old).Contains("file.exe")&&CsvCell("=1+1")=="\"'=1+1\"","Legacy history and safe CSV");
  Verify(E.Db.Read<List<Log>>("logs",null).Any(l=>l.AssetKey==failed.AssetKey&&l.Error),"Structured log persisted");
  E.Jobs.Clear();E.Files.Clear();E.State.Clear();C.Repos.Clear();E.Releases.Clear();
  C.Root=Path.Combine(Home,"test-downloads");C.Parallel=1;C.Proxy="direct";C.UseAria=false;C.Retry=0;C.Keep=0;
  var repo=new Repo{Id="test/package",Name="Package"};C.Repos.Add(repo);
  using var server=new RangeFixture();
  string hash=Convert.ToHexString(SHA256.HashData(server.Data));
  var apk=new Asset(11,"app-arm64.apk",server.Data.Length,"date","sha256:"+hash,server.Url);
  var exe=apk with{id=12,name="app-windows-x64.exe"};
  var release=new Release(42,"v1.2.3","", "https://github.com/test/package/releases",new[]{apk,exe});
  E.TestRequest=(_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(Serialize(release))});
  E.Releases[repo.Id]=release;
  async Task VerifyChoices(bool existing){
   // Use the real modal dialog, including the automatically matched checkboxes.
   bool? result=null;
   var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(60)};
   timer.Tick+=(_,_)=>{
    var dialog=OwnedWindows.Cast<Window>().FirstOrDefault(w=>w.IsVisible);
    if(dialog==null)return;
    timer.Stop();
    var boxes=MigrationControls<CheckBox>(dialog).ToArray();
    result=boxes.Length==2&&boxes.All(b=>b.IsChecked!=existing);
    dialog.Close();
   };
   timer.Start();
   try{await SelectFiles(new[]{repo},existing);}finally{timer.Stop();}
   Verify(result==true,existing?"Verified files default to unchecked":"Both matched assets preselected");
  }
  await VerifyChoices(false);
  Job Create(Asset asset)=>new(){R=repo,L=release,P=new(asset==apk?"Android":"Windows",asset)};
  int transfers=0;
  E.TestTransfer=(a,tmp,j)=>{transfers++;return E.DownloadPackage(a,tmp,j,true);};
  C.Keep=1;
  var oldFiles=new[]{apk,exe}.Select(asset=>{
   var old=Create(asset);old.L=release with {id=41,tag_name="v1.2.2"};
   var path=Path.Combine(C.PackageDir(repo,old.L.tag_name,old.P.Platform),"old-"+asset.name);
   Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,"old package");
   var entry=new Entry(repo.Id,old.P.Platform,old.L.tag_name,old.AssetKey,path,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
   E.Files.Add(entry);return path;
  }).ToArray();
  var one=Create(apk);var two=Create(exe);one.Automatic=two.Automatic=true;
  Page(1);var owner=E.Enqueue(new[]{one});
  await E.Enqueue(new[]{two,Create(apk)});Verify(E.Jobs.Count==2&&two.Phase=="等待中","Append while running, suppress duplicate task");
  for(int i=0;i<200&&one.Progress<2;i++)await Task.Delay(25);
  Verify(one.Progress>0&&!one.Done,"Live HTTP progress");
  E.Control(new[]{one},true);
  for(int i=0;i<150&&two.Progress<1;i++)await Task.Delay(25);
  Verify(one.Phase=="已暂停"&&two.Progress>0,"Pause releases concurrency slot");
  E.Control(new[]{two},null);E.Control(new[]{one},false);
  await owner.WaitAsync(TimeSpan.FromSeconds(30));
  Verify(one.Success&&two.Phase=="已取消"&&E.Files.Count==3&&oldFiles.All(File.Exists)&&E.State[repo.Id]!="下载成功","Cancel one platform, resume other");
  Verify(E.Logs.Any(l=>l.RepoId==repo.Id&&l.Event=="跳过旧版本清理"&&l.Message=="下载未全部成功"),"Incomplete download logged");
  Click((Button)actions.Children[2]);Verify(E.Session.Count()==1&&!E.Session.Contains(one),"Clear completed only");
  int before=transfers;
  await RetryJobs(new[]{two});
  Verify(transfers==before+1&&E.Files.Count==2&&oldFiles.All(path=>!File.Exists(path))&&E.State[repo.Id]=="下载成功","Retry only the selected platform");
  Verify(E.Logs.Count(l=>l.RepoId==repo.Id&&l.Event=="已清理旧版本")==2,"Both platform cleanups logged");
  before=transfers;
  await E.Run(new[]{repo},true,manual:release);
  await E.Run(new[]{repo},true,manual:release);
  Verify(E.Jobs.Count==0&&transfers==before&&E.Files.Count==2,"Two repeated checks, zero transfers");
  var all=new[]{Create(apk),Create(exe)};
  foreach(var job in all)job.Pause=true;
  var waiting=E.Enqueue(all);Click((Button)actions.Children[1]);await waiting.WaitAsync(TimeSpan.FromSeconds(10));
  Verify(all.All(j=>j.Reused)&&transfers==before,"Resume all, recheck existing files before transfer");
  await VerifyChoices(true);
  all=new[]{Create(apk),Create(exe)};
  all[0].Pause=all[1].Pause=true;
  waiting=E.Enqueue(all);
  E.Control(all,null);
  await waiting.WaitAsync(TimeSpan.FromSeconds(10));
  Verify(all.All(j=>j.Phase=="已取消")&&transfers==before,"Cancel queued files while all slots paused");
  E.TestTransfer=null;
 }
}
