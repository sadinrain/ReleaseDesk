partial class Desk {
 int platform;
 Button updatesButton;
 void ResetLibrary(){searches[0]="";category[0]=platform=0;offsets[0]=0;}
 void LibraryTools(){
  var more=Options("更多操作",m=>{
   Command(m,"批量导入",Batch);Option(m,"扫描本地文件",()=>LocalTools(false));
   Option(m,"管理历史安装包",ReviewHistoryFiles);
   Command(m,"查看独立目录",CustomFolders);
  });
  more.Background=Paper;more.BorderBrush=ButtonEdge;more.BorderThickness=new(1);more.Margin=new(4,0,0,0);more.MinHeight=35;more.Width=35;
  actions.Children.Add(Btn("检查全部",()=>Scan(false)));
  actions.Children.Add(B("＋ 添加仓库",()=>Editor(null),true));
  actions.Children.Add(more);
  updatesButton=Btn("",()=>SelectFiles(Updates(),false));updatesButton.Foreground=Blue;updatesButton.FontSize=13;updatesButton.Margin=new(0);
  var tools=Columns((-3,Search("搜索软件或仓库")),(0,Selector("平台",new[]{"全部平台","Android","Windows"},platform,120,i=>platform=i)),
   (-1,new Border()),(0,updatesButton));
  tools.ColumnDefinitions[0].MaxWidth=318;tools.Margin=new(0,0,6,16);settingsTop.Children.Add(tools);
 }
 void CustomFolders(){
  var list=Stack();var buttons=Row();var window=Dialog("独立下载目录",list,buttons);
  foreach(var r in C.Repos.Where(x=>x.Custom!="")){
   var ops=Row(B("打开",()=>Folder(r)),B("编辑",()=>{window.Close();Editor(r);}));
   list.Children.Add(Box(Split(Stack(T(r.Name,15,TextColor,true),T(C.Location(r),13,Muted)),ops)));
  }
  if(list.Children.Count==0)list.Children.Add(Box(T("所有仓库均跟随全局下载目录。",14,Muted)));
  buttons.Children.Add(B("关闭",window.Close));window.ShowDialog();
 }
 Repo[] Updates()=>C.Repos.Where(r=>r.Enabled&&RepoState(r)=="有更新").ToArray();
 string RepoState(Repo r){
  if(!r.Enabled)return "已停用";
  var active=E.Jobs.Where(x=>!x.Done&&x.R.Id==r.Id).ToArray();
  if(active.Length!=0)return active.OrderBy(j=>j.Phase switch{"下载中"=>0,"已暂停"=>1,_=>2}).First().Phase;
  var state=E.State.GetValueOrDefault(r.Id,"待检查");
  return state switch{"下载成功"=>"已是最新","等待下载" or "检查中…" when !E.Busy=>"待检查",_=>state};
 }
 static bool RepoFilter(string state,int tab)=>tab switch{
  1=>state=="有更新",2=>state=="已是最新",3=>state is "下载中" or "等待中" or "已暂停" or "取消中" or "检查中…",
  4=>Engine.Problem(state),5=>state=="已停用",_=>true};
 void Library(){
  var list=C.Repos.Where(r=>(platform==0||(platform==1?r.Android:r.Windows)>0)
    &&(r.Name+" "+r.Id).Contains(searches[0].Trim(),StringComparison.OrdinalIgnoreCase))
    .Select(r=>(repo:r,state:RepoState(r))).ToList();
  Counts(list,(x,n)=>RepoFilter(x.state,n));
  int updates=Updates().Length;
  updatesButton.Content=updates>0?$"下载全部更新 ({updates})":"下载全部更新";updatesButton.IsEnabled=updates>0;
  var visible=list.Where(x=>RepoFilter(x.state,category[0])).ToArray();
  if(C.Repos.Count==0){Empty("输入 owner/repo，添加第一个 GitHub 仓库","＋ 添加仓库",()=>Editor(null));return;}
  if(visible.Length==0){Empty("没有符合条件的软件","查看全部",()=>{ResetLibrary();Page(0);});return;}
  var rows=Stack();
  var cols=new[]{"软件 / 仓库","平台","本地 / 最新版本","状态","操作"}.Select(name=>Label(name,12,Muted)).ToArray();
  cols[4].Margin=new(12,0,0,0);rows.Children.Add(Rule(RepoColumns(cols),false,11));
  foreach(var (repo,state) in visible)rows.Children.Add(RepositoryRow(repo,state));
  body.Children.Add(PanelCard(rows));
  var last=E.Logs.FirstOrDefault(l=>LogKind(l)=="版本检查")?.Date;
  var note=Label($"显示 {visible.Length} / {C.Repos.Count} 个仓库"+(last==null?"":"    ·    上次检查 "+last),12,Muted);
  note.HorizontalAlignment=HorizontalAlignment.Center;body.Children.Add(Space(note,0,14));
 }
 Grid RepoColumns(params FrameworkElement[] cells)=>Columns((-1.55,cells[0]),(70,cells[1]),(-1.22,cells[2]),(102,cells[3]),(121,cells[4]));
 FrameworkElement Platforms(Repo r){
  var p=Row();p.ToolTip=string.Join(" / ",new[]{r.Android>0?"Android":null,r.Windows>0?"Windows":null}.Where(x=>x!=null));
  if(r.Android>0){
   var path=new System.Windows.Shapes.Path{Fill=ok,Data=Geometry.Parse("F0 M1,14 Q2,8 7,6 L5,2 6,1 8,5 Q12,4 16,5 L18,1 19,2 17,6 Q22,8 23,14 Z M7,10 A1,1 0 1 0 9,10 A1,1 0 1 0 7,10 M15,10 A1,1 0 1 0 17,10 A1,1 0 1 0 15,10"),Width=18,Height=12,Stretch=Stretch.Fill,VerticalAlignment=VerticalAlignment.Center};
   Accessible(path,"Android");p.Children.Add(path);
  }
  if(r.Windows>0){
   var win=new System.Windows.Shapes.Path{Fill=Blue,Data=Geometry.Parse("M0,0H7V7H0Z M9,0H16V7H9Z M0,9H7V16H0Z M9,9H16V16H9Z"),Width=15,Height=15,Stretch=Stretch.Fill};
   Accessible(win,"Windows");p.Children.Add(Space(win,r.Android>0?12:0));
  }
  return p;
 }
 FrameworkElement RepositoryRow(Repo r,string state){
  var identity=Columns((49,Space(Picture(r),0,0,11)),(-1,Stack(Short(r.Name,15,TextColor,true),Space(Short(r.Id,12,Muted),0,4))));
  var name=Btn("",()=>Details(r));name.Background=Brushes.Transparent;name.BorderThickness=new(0);name.Content=identity;
  name.Padding=new(0);name.Margin=new(0,0,8,0);name.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  Accessible(name,r.Name+" 版本与文件");name.ToolTip=r.Id+(r.Pre?" · 含预发布":"")+(r.Custom!=""?"\n独立目录  "+C.Location(r):"");
  var local=E.Files.Where(f=>f.Repo==r.Id&&File.Exists(f.Path)).GroupBy(f=>f.Platform).Select(g=>g.Last()).ToArray();
  var latest=E.Releases.GetValueOrDefault(r.Id)?.tag_name;
  if(latest==null&&state!="待检查"){
   try{latest=E.Snapshot(r)?.Value.tag_name;}catch(JsonException){/* A damaged cache must not block the main window. */}
  }
  var versions=local.Select(x=>x.Tag).Distinct().ToArray();
  string previous=versions.Length==0?"尚未下载":versions.Length==1?versions[0]:"多个版本";
  var version=new WrapPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,6,0)};
  bool newer=latest!=null&&latest!=previous&&r.Enabled;
  version.Children.Add(Short(previous,12.5,newer||versions.Length==0?Muted:TextColor,!newer&&versions.Length!=0));
  if(newer)version.Children.Add(Short(" → "+latest,12.5,Blue,true));
  version.ToolTip=string.Join("\n",local.Select(x=>x.Platform+"  "+x.Tag))+(latest==null?"":"\n最新  "+latest);
  bool issue=Engine.Problem(state);
  var badge=TagBadge(issue?(state=="未全部完成"?"下载异常":"检查异常"):state,issue?bad:state=="已是最新"?ok:state=="已暂停"?amber:state is "已停用" or "待检查"?Muted:Blue,
   issue?"\uE783":state=="已是最新"?"\uE73E":state=="有更新"?"\uE74A":state is "已暂停" or "已停用"?"\uE769":state=="下载中"?"\uE896":null);
  badge.ToolTip=state+(E.Cached.Contains(r.Id)?" · 缓存":"");
  Button quick=state switch{
   "已停用"=>B("启用",()=>ToggleRepo(r)),
   "有更新"=>Btn("下载",()=>SelectFiles(new[]{r},false)),
   "已暂停" or "下载中" or "等待中" or "取消中"=>B("任务",()=>GoTask(E.Jobs.FirstOrDefault(j=>j.R.Id==r.Id&&j.Phase==state))),
   "未全部完成" when E.Jobs.Any(j=>j.R.Id==r.Id&&j.Failed)=>Btn("重试",()=>RetryJobs(E.Jobs.Where(j=>j.R.Id==r.Id&&j.Failed))),
   "未匹配安装包"=>B("编辑",()=>Editor(r)),
   "待检查" or "本地已核对"=>Btn("检查",()=>CheckOne(r)),
   _ when issue=>Btn("重试",()=>CheckOne(r)),
   _=>Btn("详情",()=>Details(r))};
  Tiny(quick,state=="有更新"||issue);quick.MinWidth=52;
  var buttons=Row(quick,IconBtn("\uE8B7",r.Custom!=""?"独立目录 · "+C.Location(r):"下载目录",()=>Folder(r)),
   Options("更多操作 · "+r.Name,m=>{
    Option(m,"版本与文件",()=>Details(r));Option(m,"检查版本",()=>CheckOne(r));
    Command(m,"编辑仓库",()=>Editor(r));Command(m,"查看记录",()=>ForRepo(r));
    Command(m,"仓库主页",()=>Open("https://github.com/"+r.Id));
    m.Items.Add(new Separator());Command(m,r.Enabled?"停用仓库":"启用仓库",()=>ToggleRepo(r));
    Command(m,"移除仓库",()=>RemoveRepo(r),true);
   }));
  var line=Rule(RepoColumns(name,Platforms(r),version,badge,buttons),true,14);line.MinHeight=73;
  if(!r.Enabled)name.Opacity=.65;return line;
 }
 async Task CheckOne(Repo r){
  if(!CanEdit())return;
  await E.Run(new[]{r},false,fresh:true);
 }
 void ToggleRepo(Repo r){
  if(!CanEdit())return;
  r.Enabled=!r.Enabled;E.Log(r.Name,r.Enabled?"启用仓库":"停用仓库","","文件管理",r);Save();
 }
 void RemoveRepo(Repo r){
  if(!CanEdit()||MessageBox.Show(this,$"从列表移除 {r.Name}？已下载文件和更新记录会保留。","移除仓库",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  C.Repos.Remove(r);E.State.Remove(r.Id);E.Db.Save("state",E.State);E.Releases.Remove(r.Id);
  E.Log(r.Name,"移除仓库",category:"文件管理",repo:r);Save();
 }
}
