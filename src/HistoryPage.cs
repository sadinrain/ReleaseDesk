using Microsoft.Win32;
using System.Globalization;

partial class Desk {
 int historyLimit=40,dayFilter;
 string logRepo="";
 readonly HashSet<Log> expanded=new(ReferenceEqualityComparer.Instance);
 static string LogKind(Log l){
  if(!string.IsNullOrEmpty(l.Category))return l.Category;
  if(Regex.IsMatch(l.Message,"迁移|已识别|已移入|本地扫描|本地校验|本地文件|清理|修复路径|匹配 [0-9]+/"))return "文件管理";
  return Regex.IsMatch(l.Message,@"aria2|HttpClient|下载成功|已取消|下载失败|\.apk · |\.exe · ")?"下载":"版本检查";
 }
 static bool ErrorLog(Log log)=>log.Error||log.Category==null&&Regex.IsMatch(log.Message,"失败|异常|未匹配安装包|限流|未全部完成|访问受限|仓库或版本不可用");
 static DateTime LogTime(Log l)=>DateTime.TryParseExact(l.Date,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)?date:DateTime.MinValue;
 Repo LogOwner(Log l)=>C.Repos.FirstOrDefault(r=>string.IsNullOrEmpty(l.RepoId)?r.Name==l.Name||r.Id==l.Name:r.Id==l.RepoId);
 void ForRepo(Repo r){
  logRepo=r.Id;searches[2]="";dayFilter=category[2]=0;historyLimit=40;Page(2);scroll.ScrollToTop();
 }
 void HistoryTools(){
  var choices=C.Repos.Select(r=>(id:r.Id,name:r.Name)).ToList();
  foreach(var log in E.Logs.Where(l=>!string.IsNullOrEmpty(l.RepoId)).DistinctBy(l=>l.RepoId)){
   if(!choices.Any(x=>x.id==log.RepoId))choices.Add((log.RepoId,log.Name+"（已移除）"));
  }
  choices.Insert(0,("","全部软件"));
  int index=Math.Max(0,choices.FindIndex(x=>x.id==logRepo));logRepo=choices[index].id;
  var tools=Columns((-4,Search("搜索软件、版本或记录")),(0,Selector("按软件筛选",choices.Select(x=>x.name).ToArray(),index,156,i=>logRepo=choices[i].id)),
   (0,Selector("时间范围",new[]{"全部时间","今天","最近两天","近 7 天","近 30 天"},dayFilter,128,i=>dayFilter=i)),(-1,new Border()));
  tools.ColumnDefinitions[0].MaxWidth=318;settingsTop.Children.Add(Space(tools,0,0,6,16));
  actions.Children.Add(B("导出记录",ExportLogs));
 }
 static bool InCategory(Log log,int index)=>index==0||(index==4?ErrorLog(log):LogKind(log)==categories[2][index]);
 List<Log> FilterLogs(){
  var days=new[]{0,1,2,7,30}[dayFilter];string q=searches[2].Trim();
  return E.Logs.Where(l=>(days==0||LogTime(l)>=DateTime.Today.AddDays(1-days))
   &&(logRepo==""||l.RepoId==logRepo||l.RepoId==null&&LogOwner(l)?.Id==logRepo)
   &&(q.Length==0||LogDetails(l).Contains(q,StringComparison.OrdinalIgnoreCase))).ToList();
 }
 IEnumerable<Log> ShownLogs()=>FilterLogs().Where(l=>InCategory(l,category[2]));
 void History(){
  var logs=FilterLogs();Counts(logs,InCategory);
  var visible=logs.Where(l=>InCategory(l,category[2])).ToList();
  if(visible.Count==0){
   if(E.Logs.Count==0)Empty("暂无更新记录","前往软件管理",()=>Page(0));
   else Empty("没有匹配的记录","查看全部",()=>{category[2]=dayFilter=0;searches[2]=logRepo="";Page(2);});return;
  }
  expanded.RemoveWhere(l=>!E.Logs.Contains(l));
  foreach(var group in visible.Take(historyLimit).GroupBy(l=>LogTime(l).Date)){
   DateTime day=group.Key;string today=day==DateTime.Today?"今天":day==DateTime.Today.AddDays(-1)?"昨天":"";
   string date=day==DateTime.MinValue?"较早记录":day.ToString(day.Year==DateTime.Today.Year?"M 月 d 日":"yyyy 年 M 月 d 日");
   body.Children.Add(Heading("\uE81C",today==""?date:today,today==""?"":date,Label(group.Count()+" 条记录",12,Muted)));
   var lines=Stack();
   foreach(var log in group)lines.Children.Add(EventRow(log,lines.Children.Count>0));
   body.Children.Add(PanelCard(lines));
  }
  if(visible.Count>historyLimit)body.Children.Add(Space(B($"加载更多   {historyLimit} / {visible.Count}",()=>{historyLimit+=40;DrawWork();}),0,14));
 }
 static string LogDetails(Log l){
  var lines=new List<string>{l.Date+"    "+l.Name+"    "+(l.Event??LogKind(l)),l.Message};
  if(!string.IsNullOrEmpty(l.RepoId))lines.Add("仓库       "+l.RepoId);
  if(l.AssetName!=null){
   lines.Add("安装包    "+l.AssetName);lines.Add("平台       "+l.Platform+"    "+l.Tag);
   lines.Add("引擎       "+l.EngineName+"    "+Size(l.Bytes)+"    "+l.Percent+"%");
  }
  if(!string.IsNullOrEmpty(l.Location))lines.Add("位置       "+l.Location);
  return string.Join("\n",lines);
 }
 FrameworkElement EventRow(Log l,bool separator){
  string kind=LogKind(l),title=l.Event??(ErrorLog(l)?"异常":kind);
  bool done=title is "下载完成" or "复用已有文件" or "已是最新";
  var brush=ErrorLog(l)?bad:done?ok:title=="已暂停"?amber:kind=="文件管理"?Muted:Blue;
  string symbol=ErrorLog(l)?"\uE783":done?"\uE73E":kind=="下载"?"\uE896":kind=="文件管理"?"\uE8B7":"\uE72C";
  var time=LogTime(l);var stamp=Label(time==DateTime.MinValue?"—":time.ToString("HH:mm:ss"),12,Muted);
  var badge=TagBadge(title,brush);badge.Margin=new(9,0,0,0);var marker=TagBadge("",brush,symbol);marker.CornerRadius=new(16);marker.Padding=new(8);marker.Width=marker.Height=29;marker.Child=Symbol(symbol,brush,13);
  var headline=Columns((-1,Short(l.Name,15,TextColor,true)),(0,badge));
  headline.HorizontalAlignment=HorizontalAlignment.Left;
  var summary=l.AssetName==null||l.Error?l.Message:$"{l.Platform} · {l.Tag} · {Size(l.Bytes)} · {l.EngineName}";
  var info=Stack(headline,Space(Short(summary,12.5,Muted),0,5));
  var repo=LogOwner(l);
  var toggle=Btn("",()=>Task.CompletedTask);
  toggle.Content=Columns((67,stamp),(42,marker),(-1,info));toggle.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  toggle.Margin=new(0);toggle.Padding=new(0);toggle.BorderThickness=new(0);toggle.Background=Brushes.Transparent;
  var details=Stack();var arrow=IconBtn("\uE76C","展开详情",()=>{});
  void Expand(bool open){
   string hint=open?"收起详情":"展开详情";Accessible(toggle,hint+" · "+l.Name);Accessible(arrow,hint);arrow.ToolTip=hint;
   arrow.Content=Symbol(open?"\uE70D":"\uE76C",Muted,13);
   details.Children.Clear();details.Visibility=open?Visibility.Visible:Visibility.Collapsed;
   if(!open){expanded.Remove(l);return;}
   expanded.Add(l);
   var ops=Row(Tiny(B("复制详情",()=>Clipboard.SetText(LogDetails(l)))));
   if(repo!=null){
    ops.Children.Add(Tiny(Btn("版本与文件",()=>Details(repo))));
    ops.Children.Add(Tiny(B("仅看此软件",()=>ForRepo(repo))));
   }
   if(l.Url?.StartsWith("https://github.com/",StringComparison.OrdinalIgnoreCase)==true)ops.Children.Add(Tiny(B("发布页",()=>Open(l.Url))));
   details.Margin=new(109,11,10,6);
   void FieldRow(string key,string value){
    if(string.IsNullOrEmpty(value))return;
    details.Children.Add(Space(Columns((84,Label(key,13,Muted)),(-1,Label(value,13))),0,1,0,8));
   }
   FieldRow("发生时间",l.Date);FieldRow("仓库",l.RepoId);FieldRow("安装包",l.AssetName);FieldRow("保存位置",l.Location);
   if(l.AssetName!=null){
    FieldRow("平台与版本",l.Platform+"    "+l.Tag);FieldRow("下载引擎",l.EngineName);
    FieldRow("文件大小",Size(l.Bytes));FieldRow("进度",l.Percent+"%");
   }
   if(l.AssetName==null||l.Error)FieldRow("详情",l.Message);
   details.Children.Add(Space(ops,0,6));
  }
  void Flip(){Expand(!expanded.Contains(l));if(expanded.Contains(l))details.BringIntoView();}
  toggle.Click+=(_,_)=>Flip();arrow.Click+=(_,_)=>Flip();Expand(expanded.Contains(l));
  FrameworkElement quick=null;
  var active=E.Jobs.FirstOrDefault(j=>!j.Done&&j.R.Id==l.RepoId&&j.AssetKey==l.AssetKey);
  if(active!=null)quick=Tiny(B("查看任务",()=>GoTask(active)));
  else if(repo!=null&&l.Error&&l.AssetKey!=null)quick=Tiny(Btn("重试",()=>RetryEvent(l,repo)),true);
  else if(l.Location!=null&&done)quick=Tiny(B("目录",()=>Open(Path.GetDirectoryName(l.Location))));
  else if(repo!=null&&kind=="版本检查"&&ErrorLog(l))quick=Tiny(Btn("重试",()=>CheckOne(repo)));
  else if(repo!=null&&title=="有更新"&&RepoState(repo)=="有更新")quick=Tiny(Btn("下载",()=>SelectFiles(new[]{repo},false)),true);
  var line=Columns((-1,toggle),(0,Space(quick??new Border(),7,0,4)),(31,arrow));
  return Rule(Stack(line,details),separator,13);
 }
 async Task RetryEvent(Log log,Repo r){
  var l=await ResolveRelease(r);
  var file=Installers(l).FirstOrDefault(p=>Key(l,p.File)==log.AssetKey);
  if(file==null){MessageBox.Show(this,"原安装包已不在当前发布中，请重新选择版本与文件。");await Details(r);return;}
  await Submit(new[]{new Job{R=r,L=l,P=file,Automatic=Match(r,l).Any(p=>p.File.id==file.File.id)}});
 }
 static string CsvCell(string value){
  value??="";
  if(Regex.IsMatch(value,@"^\s*[=+\-@]"))value="'"+value;
  return "\""+value.Replace("\"","\"\"")+"\"";
 }
 static string Csv(Log l)=>string.Join(",",new[]{l.Date,l.Name,l.RepoId,LogKind(l),l.Event,l.Message,l.Platform,l.Tag,l.AssetName,l.EngineName,l.Location,l.Url}.Select(CsvCell));
 void ExportLogs(){
  var rows=ShownLogs().ToArray();
  if(rows.Length==0){MessageBox.Show(this,"没有可导出的记录。");return;}
  var dialog=new SaveFileDialog{FileName=$"ReleaseDesk-{DateTime.Now:yyyyMMdd-HHmm}.csv",Filter="CSV 文件|*.csv",Title=$"导出 {rows.Length} 条记录（含本地路径）"};
  if(dialog.ShowDialog(this)==true){
   File.WriteAllLines(dialog.FileName,rows.Select(Csv).Prepend("时间,软件,仓库,分类,事件,内容,平台,版本,安装包,引擎,位置,链接"),new UTF8Encoding(true));
  }
 }
}
