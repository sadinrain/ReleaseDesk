using System.Windows.Controls.Primitives;
partial class Desk {
 sealed partial class Prefs {
  internal void SetTime(string old,string value){
   var times=SystemTasks.Times(Draft).Select(x=>x.ToString("HH:mm",System.Globalization.CultureInfo.InvariantCulture)).ToList();
   if(old!=null)times.Remove(old);
   if(value!=null){
    if(times.Contains(value))throw new ArgumentException("该时间已存在。");
    times.Add(value);
   }
   if(times.Count is 0 or >40)throw new ArgumentException("请保留 1 至 40 个检查时间。");
   Draft.Times=string.Join(",",times.Order(StringComparer.Ordinal));Changed();
  }
  void PickTime(string old,Action redraw){
   var value=old??"08:00";
   var hours=Choice(int.Parse(value[..2]),Enumerable.Range(0,24).Select(i=>i.ToString("00")).ToArray(),_=>{},90);
   var minutes=Choice(int.Parse(value[3..]),Enumerable.Range(0,60).Select(i=>i.ToString("00")).ToArray(),_=>{},90);
   Name(hours,"小时");Name(minutes,"分钟");
   var w=Modal(old==null?"添加检查时间":"编辑检查时间",360);
   var ops=d.Row();
   void Finish(string time){SetTime(old,time);redraw();w.Close();}
   if(old!=null)ops.Children.Add(d.B("删除",()=>Finish(null)));
   ops.Children.Add(d.B("取消",w.Close));ops.Children.Add(d.B("确定",()=>Finish($"{hours.SelectedIndex:00}:{minutes.SelectedIndex:00}"),true));
   w.Content=Pad(d.Stack(d.T("每天在以下时间检查更新",15,d.TextColor,true),d.Row(hours,d.T("时   "),minutes,d.T("分")),ops));
   w.ShowDialog();
  }
  Window Modal(string title,int width)=>new(){Title=title,Width=width,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=d,Background=d.Bg,Foreground=d.TextColor,FontFamily=d.FontFamily,ResizeMode=ResizeMode.NoResize};
  static Border Pad(UIElement item)=>new(){Padding=new(20),Child=item};
  StackPanel General(){
   var colors=d.Row();
   void Paint(){
    int mode=Draft.FollowSystem?2:Draft.Dark?1:0;
    for(int i=0;i<colors.Children.Count;i++){
     var b=(Button)colors.Children[i];b.BorderBrush=i==mode?d.Blue:d.ButtonEdge;b.Foreground=i==mode?d.Blue:d.TextColor;
     b.Background=i==mode?d.Tint:d.Paper;
    }
   }
   for(int i=0;i<3;i++){
    int k=i;
    var choice=Small(new[]{"浅色","深色","跟随系统"}[i],()=>{
     Draft.FollowSystem=k==2;if(k!=2)Draft.Dark=k==1;
     d.SyncTheme(Draft.EffectiveDark);Paint();Changed();
    });
    var icon=Glyph(new[]{"\uE706","\uE708","\uE7F4"}[i],d.Blue,15);icon.Margin=new(0,0,6,0);
    var title=Label(choice.Content.ToString(),13);title.ClearValue(TextBlock.ForegroundProperty);choice.Content=d.Row(icon,title);
    colors.Children.Add(choice);
   }
   Paint();
   var timeSlots=d.Row();timeSlots.MaxWidth=390;timeSlots.Margin=new(0,0,8,0);
   void Times(){
    timeSlots.Children.Clear();
    foreach(var t in SystemTasks.Times(Draft)){
     var value=t.ToString("HH:mm",System.Globalization.CultureInfo.InvariantCulture);
     var b=Small(value,()=>PickTime(value,Times));b.ToolTip="编辑或删除此时间";b.Margin=new(3);
     timeSlots.Children.Add(b);
    }
    timeSlots.Children.Add(Small("＋ 添加时间",()=>PickTime(null,Times)));
    timeSlots.Visibility=Show(Draft.Daily);
   }
   Times();
   return d.Stack(
    Group("\uE706","外观与启动",Card(
     Setting("颜色模式","跟随系统时，配色随 Windows 应用模式切换。",colors,"外观 浅色 深色 主题"),
     Setting("登录 Windows 后启动","",Toggle(Draft.Startup,x=>Draft.Startup=x),"开机 自启"),
     Setting("启动时最小化到托盘","",Toggle(Draft.Hidden,x=>Draft.Hidden=x),"隐藏"))),
    Group("\uE823","计划任务",Card(
     Setting("每日定时检查","点击时间可编辑或删除。",d.Row(timeSlots,Toggle(Draft.Daily,x=>{Draft.Daily=x;Times();})),"时间 计划 闹钟"),
     Setting("错过后补执行","",Toggle(Draft.CatchUp,x=>Draft.CatchUp=x)),
     Setting("检查到新版本时自动下载","",Toggle(Draft.Auto,x=>Draft.Auto=x)),
     Setting("下载完成后通知","",Toggle(Draft.Notify,x=>Draft.Notify=x)))));
  }

  internal string Example(string platform){
   var repo=new Repo{Name="Kazumi",Id="Predidit/Kazumi"};
   return Draft.PackageDir(repo,"v2.5.0",platform);
  }
  static readonly int[] modes={3,1,4,0,2};
  internal ComboBox structure;
  StackPanel Storage(){
   var root=Label("",13,d.Muted);root.Margin=new(0,3,0,0);
   var demo=Label("",13,d.Blue,true);demo.Margin=new(9,0,0,0);demo.HorizontalAlignment=HorizontalAlignment.Left;
   var folder=Glyph("\uE8B7");folder.Margin=new(0,0,9,0);
   var preview=new Border{Padding=new(13,9,13,9),Background=d.Tint,CornerRadius=new(7),Margin=new(0,7,0,0),
    Child=d.Split(d.Row(folder,Label("保存示例",13,d.Muted)),demo)};
   void Draw(){
    root.Text=Draft.Base;root.ToolTip=Draft.Root;
    demo.Text=Path.GetRelativePath(Draft.Base,Example("Android")).Replace(@"\","   ›   ");
    var leaf=Path.GetFileName(Draft.Base);demo.Text=(leaf==""?Draft.Base:leaf)+"   ›   "+demo.Text;
    preview.ToolTip=Example("Android")+"\n"+Example("Windows");
   }
   structure=Choice(Array.IndexOf(modes,Draft.Layout),new[]{"平台 / 软件名","软件名 / 平台","按平台集中存放","仅软件名（旧版）","软件名 / 版本 / 平台（旧版）"},i=>{Draft.Layout=modes[i];Draw();});
   Draw();
   var pathArea=d.Stack(Label("下载根目录"),root);pathArea.VerticalAlignment=VerticalAlignment.Center;
   var button=Small("更改目录",()=>ChooseRoot(Draw));
   var slot=new DockPanel();DockPanel.SetDock(button,Dock.Right);slot.Children.Add(button);slot.Children.Add(pathArea);
   var pathRow=new Border{Child=slot,Padding=new(0,13,0,13)};
   entries.Add((building,"下载根目录","下载根目录 保存位置 路径 系统目录 相对路径",pathRow));
   int custom=Draft.Repos.Count(r=>r.Custom!="");
   var manage=Small($"独立目录  ·  {custom} 个仓库   ›",Independent);
   manage.Foreground=d.Blue;manage.BorderThickness=new(0);manage.Margin=new(0,0,0,0);
   var items=new List<FrameworkElement>{pathRow,Setting("目录结构",custom==0?"跟随全局设置的仓库使用此规则。":"已设置独立目录的仓库保留原路径。",structure,"分类 平台 保存示例 安卓 Windows",preview)};
   if(custom>0)items.Add(Setting("仓库例外","",manage,"独立目录 自定义 下载位置"));
   else entries.Add((building,"独立目录 · 在编辑仓库时设置","独立目录 自定义 下载位置",pathRow));
   var keepBox=d.Input((Draft.Keep>5?Draft.Keep:6).ToString());
   bool customKeep=Draft.Keep>5;
   var quantity=NumericEditor(keepBox,"保留版本数","个版本",value=>{
    if(!customKeep)return null;
    if(!int.TryParse(value,out var count)||count<1)return "请输入正整数";
    Draft.Keep=count;return null;
   });
   quantity.Visibility=Show(customKeep);
   var presets=Choice(customKeep?6:Draft.Keep,new[]{"全部保留","仅保留最新版","最近 2 个版本","最近 3 个版本","最近 4 个版本","最近 5 个版本","自定义数量…"},i=>{
    customKeep=i==6;quantity.Visibility=Show(customKeep);
    if(!customKeep)Draft.Keep=i;
    validate[keepBox]();
   });
   quantity.Margin=new(0,7,0,0);
   var keep=d.Stack(presets,quantity);
   var tools=new UniformGrid{Columns=3,Margin=new(0,0,-9,0)};
   void Tool(string icon,string title,Func<Task> action){
    var b=d.Btn("",action);b.HorizontalAlignment=HorizontalAlignment.Stretch;b.Margin=new(0,0,9,0);b.Padding=new(12,12,12,12);b.MinHeight=58;
    b.BorderThickness=new(0);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    var mark=new Border{Child=Glyph(icon),Padding=new(7),Background=d.Tint,CornerRadius=new(7),Margin=new(0,0,9,0)};
    var arrow=Glyph("\uE76C",d.Muted,12);var content=new DockPanel();DockPanel.SetDock(arrow,Dock.Right);
    content.Children.Add(arrow);content.Children.Add(mark);content.Children.Add(Label(title));b.Content=content;
    entries.Add((building,title,title+" 文件工具 "+(title.StartsWith("查找")?"查重 清理":"目录 空间"),b));tools.Children.Add(b);
   }
   Tool("\uE8AB","预览并迁移",async()=>{
    if(!d.CanEdit())return;
    var c=Clone(Saved);c.Root=Draft.Root;c.Layout=Draft.Layout;SystemTasks.Check(c);
    Saving=true;d.settingsTop.IsEnabled=d.body.IsEnabled=false;
    try{if(await d.ReviewLayout(c)){Changed();}}
    finally{Saving=false;d.settingsTop.IsEnabled=d.body.IsEnabled=true;}
   });
   Tool("\uE8C8","查找重复文件",()=>d.LocalTools(true));
   Tool("\uE9D2","统计目录占用",async()=>{
    var dir=Draft.Base;
    long size=await Task.Run(()=>new DirectoryInfo(dir).EnumerateFiles("*",new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint}).Sum(f=>f.Length));
    MessageBox.Show(d,dir+"\n\n文件占用   "+Size(size),"下载目录");
   });
   return d.Stack(Group("\uE8B7","保存位置",Card(items.ToArray())),
    Group("\uE8A5","文件管理",Card(Setting("保留版本数","按软件和平台分别保留最近的版本。",keep,"历史版本 清理"),
    Setting("统一重命名","关闭时保留发布者提供的原始文件名。",Toggle(Draft.Rename,x=>Draft.Rename=x),"文件名"))),
    Group("\uE9E9","文件工具",tools));
  }
  void ChooseRoot(Action refresh){
   var w=Modal("更改下载根目录",610);var path=d.Input(Draft.Root);
   path.Width=436;
   var hint=d.T("",13,d.Blue);var ok=d.B("确定",()=>{Draft.Root=path.Text.Trim();refresh();Changed();w.Close();},true);
   void Preview(){
    try{
     var config=new Config{Root=path.Text.Trim()};
     if(File.Exists(config.Base)||config.Base.IndexOfAny(new[]{'*','?','<','>','"','|'})>=0)throw new ArgumentException("请输入有效的文件夹路径");
     hint.Text="实际目录    "+config.Base;ok.IsEnabled=true;
    }catch(Exception ex){hint.Text=ex.Message;ok.IsEnabled=false;}
   }
   path.TextChanged+=(_,_)=>Preview();Preview();
   w.Content=Pad(d.Stack(d.T("下载位置",16,d.TextColor,true),d.Row(path,d.B("浏览…",()=>{
    var picker=new Microsoft.Win32.OpenFolderDialog();if(picker.ShowDialog(w)==true)path.Text=picker.FolderName;
   })),hint,d.Row(d.B("随程序移动",()=>path.Text=@".\Downloads"),d.B("系统下载目录",()=>path.Text="%DOWNLOADS%")),
    d.T(@"留空使用程序旁的 Downloads。支持相对路径、%APPDIR%、%USERPROFILE%、%DOWNLOADS%、%DOCUMENTS% 和 %DESKTOP%。",12,d.Muted),
    d.Row(d.B("取消",w.Close),ok)));
   w.ShowDialog();
  }
  void Independent(){
   var list=d.Stack();var ops=d.Row();var w=d.Dialog("独立下载目录",list,ops);
   foreach(var r in Draft.Repos.Where(x=>x.Custom!="")){
    var saved=Saved.Repos.Find(x=>x.Id==r.Id);
    var path=Draft.Location(r);
    list.Children.Add(d.Box(d.Stack(d.T(r.Name,16,d.TextColor,true),d.T(path,13,d.Muted),
     d.Row(d.B("打开目录",()=>d.Open(path)),d.B("编辑仓库",()=>{
      if(saved==null||Dirty){MessageBox.Show(w,"请先保存或撤销偏好设置，再编辑仓库。");return;}
      w.Close();d.Editor(saved);d.Page(3);
     })))));
   }
   ops.Children.Add(d.B("关闭",w.Close));w.ShowDialog();
  }
 }
}
