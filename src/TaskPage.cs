partial class Desk {
 readonly Dictionary<Job,Action> meters=new();
 readonly Queue<long> samples=new(24);
 TextBlock speedLabel;
 System.Windows.Shapes.Polyline graph;
 Job focusJob;
 long sampled;
 void UpdateWorkMeters(){
  int active=E.Jobs.Count(j=>j.Phase=="下载中");
  if(taskCount!=null)taskCount.Text=active==0?"":active.ToString();
  long rate=E.Jobs.Sum(j=>j.Rate);
  if(Environment.TickCount64-sampled>=900){
   sampled=Environment.TickCount64;samples.Enqueue(rate);if(samples.Count>24)samples.Dequeue();
  }
  if(page!=1||speedLabel==null)return;
  foreach(var tick in meters.Values)tick();
  speedLabel.Text=Size(rate)+"/s";
  double max=Math.Max(1,samples.Max());int i=24-samples.Count;
  var points=new PointCollection();
  foreach(long value in samples)points.Add(new Point(i++*3,23-21*value/max));
  graph.Points=points;
 }
 void GoTask(Job j){
  category[1]=0;focusJob=j;Page(1);scroll.ScrollToTop();
 }
 void TaskTools(){
  graph=new(){Width=71,Height=25,StrokeThickness=1.5,Stroke=Blue,VerticalAlignment=VerticalAlignment.Center,ToolTip="最近 24 秒总下载速度"};
  speedLabel=Label("",13,Blue,true);speedLabel.MinWidth=86;
  actions.Children.Add(Row(graph,Space(Symbol("\uE896",Blue,14),10,0,5),Space(speedLabel,0,0,7)));
  actions.Children.Add(B("全部暂停",()=>{
   var open=E.Jobs.Where(x=>!x.Done).ToList();E.Control(open,open.Any(j=>!j.Pause));
  }));
  actions.Children.Add(B("清除已完成",E.ClearCompleted));
 }
 void Tasks(){
  meters.Clear();
  var all=E.Session.ToList();
  bool Filter(Job j,int tab)=>tab==0||j.Phase==categories[1][tab];
  Counts(all,Filter);
  var visible=all.Where(j=>Filter(j,category[1])).ToArray();
  var toggle=(Button)actions.Children[1];toggle.Content=all.Any(j=>!j.Done&&!j.Pause)?"全部暂停":"全部继续";
  toggle.IsEnabled=all.Any(j=>!j.Done);((Button)actions.Children[2]).IsEnabled=all.Any(j=>j.Success);
  if(visible.Length==0){
   if(all.Count==0)Empty("暂无下载任务","前往软件管理",()=>Page(0));
   else Empty("当前分类没有任务","查看全部",()=>{category[1]=0;ResetResults();});
   return;
  }
  var queue=visible.Where(j=>!j.Done).OrderBy(j=>j.Phase switch{"下载中"=>0,"等待中"=>1,_=>2}).ToArray();
  var failed=visible.Where(j=>j.Failed).ToArray();
  var cancelled=visible.Where(j=>j.Done&&j.Stop.IsCancellationRequested).ToArray();
  TaskGroup("下载队列","\uE896",queue,Label($"并发 {all.Count(j=>j.Phase=="下载中")} / {C.Parallel}",12,Muted));
  TaskGroup("需要处理","\uE783",failed,failed.Length>1?Tiny(Btn("全部重试",()=>RetryJobs(failed))):null);
  TaskGroup("已完成","\uE73E",visible.Where(j=>j.Success).Reverse().ToArray());
  TaskGroup("已取消","\uE711",cancelled,Tiny(B("清除已取消",()=>{E.Jobs.RemoveAll(j=>j.Done&&j.Stop.IsCancellationRequested);category[1]=0;RefreshWork();})));
  UpdateWorkMeters();
 }
 FrameworkElement Heading(string glyph,string caption,string count,FrameworkElement right=null){
  var left=Row(Symbol(glyph),Space(Label(caption,16,TextColor,true),9),Space(Label(count,12,Muted),9));
  return Space(Split(left,right??new Border()),0,body.Children.Count==0?1:21,0,10);
 }
 void TaskGroup(string title,string glyph,Job[] jobs,FrameworkElement extra=null){
  if(jobs.Length==0)return;
  body.Children.Add(Heading(glyph,title,jobs.Length.ToString(),extra));
  var rows=Stack();
  foreach(var job in jobs){
   var row=Rule(TaskRow(job),rows.Children.Count>0,16);
   if(job==focusJob){
    row.Background=Tint;row.CornerRadius=new(8);focusJob=null;
    Dispatcher.InvokeAsync(()=>{if(row.IsDescendantOf(body))row.BringIntoView();},DispatcherPriority.Loaded);
   }
   rows.Children.Add(row);
  }
  body.Children.Add(PanelCard(rows));
 }
 static string Estimate(Job j){
  if(j.Rate<1)return "正在估算";
  var seconds=(long)Math.Ceiling(j.P.File.size*Math.Max(0,1-j.Progress/100)/j.Rate);
  return seconds>=3600?$"剩余 {seconds/3600} 时 {seconds%3600/60} 分":$"剩余 {seconds/60:00}:{seconds%60:00}";
 }
 FrameworkElement TaskRow(Job j){
  var name=Short(j.R.Name,15,TextColor,true);
  var details=Short("",12,Muted);
  var state=TagBadge(j.Phase,j.Success?ok:j.Failed?bad:j.Pause?amber:j.Phase=="下载中"?Blue:Muted);
  var file=Short(j.P.File.name,12,Muted);
  var heading=Columns((-1,name),(-1.9,Space(details,10,0,10)),(0,state));
  heading.HorizontalAlignment=HorizontalAlignment.Left;
  var content=Stack(heading,Space(file,0,4));
  var view=Link(j.R.Name+" 任务详情",()=>{JobInfo(j);return Task.CompletedTask;},content);
  view.ToolTip="任务详情";view.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  view.Template=ButtonSkin;view.Padding=new(0);
  var info=Stack(view);var a=j.P.File;
  var bar=new Border{Height=6,CornerRadius=new(3),Background=j.Pause?Muted:Blue,HorizontalAlignment=HorizontalAlignment.Left};
  var track=new Border{Height=6,CornerRadius=new(3),Background=flat,Child=bar,ClipToBounds=true,VerticalAlignment=VerticalAlignment.Center};
  var percent=Label("",12,j.Pause?Muted:Blue,true);
  var amount=Label("",12,Muted);var rate=Label("",12,Blue,true);var eta=Short("",12,Muted);eta.HorizontalAlignment=HorizontalAlignment.Right;
  void Fill(){bar.Width=track.ActualWidth*Math.Clamp(j.Progress,0,100)/100;}
  void Update(){
   details.Text=$"{j.P.Platform} · {j.L.tag_name} · {j.EngineName}";details.ToolTip=details.Text;
   if(j.Done)return;
   Fill();percent.Text=$"{(int)j.Progress}%";amount.Text=$"{Size((long)(a.size*j.Progress/100))} / {Size(a.size)}";
   rate.Text=j.Rate>0?Size(j.Rate)+"/s":"";
   eta.Text=j.Pause?"已暂停":j.Phase=="等待中"?"等待空闲位置":j.Status.StartsWith("重试")||j.Status=="正在校验"?j.Status:Estimate(j);
   eta.ToolTip=j.Status;
  }
  Update();
  if(!j.Done){
   track.SizeChanged+=(_,_)=>Fill();meters[j]=Update;
   percent.HorizontalAlignment=HorizontalAlignment.Right;
   info.Children.Add(Space(Columns((-1,track),(46,percent)),0,8,0,4));
   info.Children.Add(Columns((0,amount),(0,Space(rate,10)),(-1,eta)));
  }else{
   string result=j.Success?Size(a.size)+(j.Reused?"  ·  已复用本地文件":a.digest?.StartsWith("sha256:",StringComparison.OrdinalIgnoreCase)==true?"  ·  SHA-256 校验通过":"  ·  已记录 SHA-256"):j.Status;
   info.Children.Add(Space(Short(result,12,j.Success?ok:j.Failed?bad:Muted),0,6));
  }
  var button=j.Success?B("目录",()=>JobFolder(j)):j.Done?Btn("重试",()=>RetryJobs(new[]{j})):B(j.Pause?"继续":"暂停",()=>E.Control(new[]{j},!j.Pause));
  Tiny(button,j.Failed||j.Pause);button.MinWidth=57;
  var menu=Options("任务操作",m=>{
   Command(m,"任务详情",()=>JobInfo(j));Command(m,"文件位置",()=>JobFolder(j));Command(m,"查看记录",()=>ForRepo(j.R));
   if(!j.Done)Command(m,"取消任务",()=>{
    if(MessageBox.Show(this,"取消下载 "+a.name+"？","取消任务",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)E.Control(new[]{j},null);
   },true);
   if(j.Success)Option(m,"重新下载",()=>RetryJobs(new[]{j},true));
  });
  var pic=Picture(j.R);pic.VerticalAlignment=VerticalAlignment.Top;
  return Columns((52,Space(pic,0,0,14)),(-1,info),(105,Space(Row(button,menu),12)));
 }
 void JobFolder(Job j){
  var path=Path.GetDirectoryName(j.Location??E.Target(j.R,j.L,j.P));
  if(Directory.Exists(path))Open(path);else Folder(j.R);
 }
 void JobInfo(Job j){
  var list=Stack(Box(Stack(T(j.R.Name+"   ·   "+j.Phase,17,TextColor,true),T(j.P.File.name),T(j.P.Platform+"   "+j.L.tag_name+"   "+Size(j.P.File.size)),
   T(j.EngineName+"   ·   "+j.Status,13,j.Failed?bad:Muted),T(j.Location??E.Target(j.R,j.L,j.P),13,Muted))));
  var ops=Row();var window=Dialog("任务详情",list,ops);window.Height=425;
  ops.Children.Add(B("文件位置",()=>JobFolder(j)));
  ops.Children.Add(B("查看记录",()=>{window.Close();ForRepo(j.R);}));
  ops.Children.Add(B("关闭",window.Close));window.ShowDialog();
 }
}
