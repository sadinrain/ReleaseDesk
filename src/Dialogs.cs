using Wpf.Ui.Appearance;
partial class Desk {
 Window Dialog(string caption,StackPanel content,WrapPanel buttons){
 var w=new Window{Title=caption,Icon=Icon,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=705,Height=Math.Min(780,SystemParameters.WorkArea.Height-60),MinWidth=480,MinHeight=420,Background=Bg,Foreground=TextColor,FontFamily=FontFamily,FontSize=14};
 var dock=new DockPanel{Margin=new(20)};DockPanel.SetDock(buttons,Dock.Bottom);dock.Children.Add(buttons);dock.Children.Add(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new(0,0,6,0)});w.Content=dock;return w;
 }
 void Editor(Repo old){
 if(!CanEdit())return;
 var r=old==null?new Repo():Clone(old);
 var id=Input(r.Id);id.IsReadOnly=old!=null;var name=Input(r.Name);
 var android=Combo(r.Android,"不下载","ARM64 优先","Universal 优先","ARM32","x86_64","x86");
 var windows=Combo(r.Windows,"不下载","x64","ARM64","x86");
 var kind=Combo(r.Kind,"安装版","便携版","两者都要");
 var enabled=Check("每日检查",r.Enabled);var pre=Check("含预发布版",r.Pre);var now=Check("保存后立即下载",old==null);
 var inc=Input(r.Include);var exc=Input(r.Exclude);var ext=Input(r.Ext);var regex=Input(r.Pattern);
 var preview=T("输入仓库后按回车可自动识别平台。",13,Muted);
 var list=Stack(Box(Stack(T("仓库信息",17,TextColor,true),Field("GitHub  ·  owner/repo",id),Field("软件名称  ·  留空使用仓库名",name),Row(enabled,pre,now))),
 Box(Stack(T("安装包选择",17,TextColor,true),Row(Field("Android",android),Field("Windows",windows),Field("Windows 类型",kind)),preview)),
 Box(Stack(T("自定义匹配规则",17,TextColor,true),T("多个值用逗号分隔。指定包含词、后缀或正则后，优先按规则筛选，架构仅用于排序。",12,Muted),Row(Field("必须全部包含",inc,270),Field("排除任一关键词",exc,270)),Field("允许后缀，例如 .apk,.exe",ext),Field("文件名正则表达式",regex))));
  var custom=Check("自定义下载位置",r.Custom!="");
 var path=Input(r.Custom);
 var sub=Combo(r.ByPlatform==null?0:r.ByPlatform.Value?1:2,"默认","创建平台子目录","不分平台");
 var actual=T("",13,Muted);
 var browse=B("浏览…",()=>{var d=new Microsoft.Win32.OpenFolderDialog();if(d.ShowDialog()==true)path.Text=d.FolderName;});
 void LocationPreview(){
 bool own=custom.IsChecked==true;
 path.IsEnabled=browse.IsEnabled=own;
 var sample=new Repo{Name=string.IsNullOrWhiteSpace(name.Text)?id.Text.Split('/').Last():name.Text.Trim(),Custom=own?path.Text.Trim():"",ByPlatform=sub.SelectedIndex==0?null:sub.SelectedIndex==1};
 if(own&&sample.Custom==""){actual.Text="请选择独立目录，程序不会追加软件名。";return;}
 try{actual.Text=(own?"自定义":"跟随全局")+"  ·  示例\n"+C.PackageDir(sample,"v1.0",windows.SelectedIndex==0?"Android":"Windows");}
 catch{actual.Text="请输入完整的文件夹路径。";}
 }
 custom.Click+=(_,_)=>LocationPreview();path.TextChanged+=(_,_)=>LocationPreview();name.TextChanged+=(_,_)=>LocationPreview();id.TextChanged+=(_,_)=>LocationPreview();sub.SelectionChanged+=(_,_)=>LocationPreview();windows.SelectionChanged+=(_,_)=>LocationPreview();LocationPreview();
 list.Children.Insert(1,Box(Stack(T("下载位置",17,TextColor,true),Row(custom,sub),Split(path,browse),Row(B("程序目录下",()=>{custom.IsChecked=true;path.Text=@".\Downloads\"+Safe(name.Text==""?id.Text.Split('/').Last():name.Text);LocationPreview();}),B("系统下载目录",()=>{custom.IsChecked=true;path.Text="%DOWNLOADS%";LocationPreview();})),actual,T("取消自定义后跟随全局。独立目录默认仅按平台分类。",12,Muted))));
var ops=Row();var w=Dialog(old==null?"添加仓库":"编辑仓库",list,ops);
 void Read(){
 r.Custom=custom.IsChecked==true?path.Text.Trim():"";if(custom.IsChecked==true&&r.Custom=="")throw new Exception("请选择自定义下载位置");r.ByPlatform=sub.SelectedIndex==0?null:sub.SelectedIndex==1;r.Id=id.Text.Trim();r.Name=name.Text.Trim()==""?r.Id.Split('/').Last():name.Text.Trim();r.Enabled=enabled.IsChecked==true;r.Pre=pre.IsChecked==true;r.Android=android.SelectedIndex;r.Windows=windows.SelectedIndex;r.Kind=kind.SelectedIndex;
 r.Include=inc.Text.Trim();r.Exclude=exc.Text.Trim();r.Ext=ext.Text.Trim();r.Pattern=regex.Text.Trim();
 var c=Clone(C);c.Repos.RemoveAll(x=>x.Id==old?.Id);c.Repos.Add(r);SystemTasks.Check(c);}
 async Task Preview(bool detect){
 Read();preview.Text="正在读取 GitHub Release…";
 var l=await E.Fetch(r);
 if(detect){
 if(name.Text=="")name.Text=r.Name;
 android.SelectedIndex=l.assets.Any(a=>a.name.EndsWith(".apk",StringComparison.OrdinalIgnoreCase))?1:0;
 windows.SelectedIndex=l.assets.Any(a=>Regex.IsMatch(a.name,@"\.(exe|msi|msix|msixbundle|appx)$|win.*\.(zip|7z)$",RegexOptions.IgnoreCase))?1:0;
 if(windows.SelectedIndex>0&&!l.assets.Any(a=>Regex.IsMatch(a.name,@"\.(exe|msi|msix|msixbundle|appx)$",RegexOptions.IgnoreCase)))kind.SelectedIndex=1;
 Read();}
 var p=Match(r,l);preview.Text=l.tag_name+"   ·   "+p.Count+" 个匹配文件\n"+string.Join("\n",p.Select(a=>a.File.name+"   "+Size(a.File.size)));
 }
 id.KeyDown+=async(_,a)=>{if(a.Key==System.Windows.Input.Key.Enter)await Guard(()=>Preview(true));};
 ops.Children.Add(Btn("识别平台",()=>Preview(true)));ops.Children.Add(Btn("预览匹配",()=>Preview(false)));
 ops.Children.Add(B("取消",w.Close));ops.Children.Add(Btn("保存仓库",async()=>{
 if(!CanEdit())return;Read();if(r.Android+r.Windows==0)throw new Exception("请选择至少一个平台");
  if(old==null)C.Repos.Add(r);else{
 bool changed=C.Location(old)!=C.Location(r)||C.PackageDir(old,"v1","Windows")!=C.PackageDir(r,"v1","Windows");
 bool move=false;
 if(changed&&E.Files.Any(f=>C.Owns(old,f))){
 var answer=MessageBox.Show(w,"是否迁移该仓库已下载的安装包？\n\n原目录："+C.PackageDir(old,"版本","Windows")+"\n新目录："+C.PackageDir(r,"版本","Windows")+"\n\n选择“否”只更改后续下载位置。已修改的文件会保留。","更改下载位置",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.No);
 if(answer==MessageBoxResult.Cancel)return;
 move=answer==MessageBoxResult.Yes;
 }
 if(move){
 bool migrating=true;w.Closing+=(_,a)=>{if(migrating)a.Cancel=true;};
 w.IsEnabled=false;
 try{var report=await E.Relocate(old,r);MessageBox.Show(report,"迁移完成");}finally{migrating=false;w.IsEnabled=true;}
 }else C.Repos[C.Repos.IndexOf(old)]=r;
 if(changed){E.State.Remove(r.Id);E.Db.Save("state",E.State);}
 }

 bool checkCustom=r.Custom!=""&&(old==null||old.Custom!=r.Custom||old.ByPlatform!=r.ByPlatform);
 Save();w.Close();if(now.IsChecked==true)await E.Run(new[]{r},true);if(checkCustom)await CheckCustomCopies(r);
 },true));w.ShowDialog();
 }
 async Task Details(Repo r){
 var l=E.Paused?E.Snapshot(r)?.Value??throw new Exception(E.PauseMessage):await E.Fetch(r);E.Releases[r.Id]=l;
 var names=Match(r,l).Select(p=>p.File.name).ToArray();
 var files=Stack();var checks=new List<(Asset a,CheckBox b)>();
 foreach(var a in l.assets.Where(x=>Regex.IsMatch(x.name,@"\.(apk|exe|msi|msix|msixbundle|zip|7z|appx)$",RegexOptions.IgnoreCase))){
 var b=Check(a.name+"  ·  "+Size(a.size),names.Contains(a.name));checks.Add((a,b));files.Children.Add(b);}
 var list=Stack(Box(Stack(T(r.Name+"    "+l.tag_name,19,TextColor,true),T((E.Paused||E.Cached.Contains(r.Id)?"当前显示发布缓存。":"")+"本次手动下载，可多选。日常检查仍使用仓库规则。",13,Muted),files)),Box(Stack(T("更新说明",17,TextColor,true),T(l.body??"无发布说明",13))));
 var ops=Row();var w=Dialog("版本与文件",list,ops);ops.Children.Add(B("GitHub Release",()=>Open(l.html_url)));
 ops.Children.Add(Btn("重新下载所选",async()=>{
 if(!CanEdit())return;
 var copy=Clone(r);copy.Manual=string.Join(",",checks.Where(x=>x.b.IsChecked==true).Select(x=>x.a.name));
 if(copy.Manual=="")throw new Exception("请勾选安装包");w.Close();Page(1);await E.Run(new[]{copy},true,true,l);},true));w.ShowDialog();
 }
 void Batch(){
 if(!CanEdit())return;
 var input=Input("",14);var ops=Row();
 var w=Dialog("批量导入",Stack(Box(Stack(T("每行一个 owner/repo，重复仓库自动跳过。"),T("使用默认平台规则。导入后点击检查全部即可下载。",13,Muted),input))),ops);
 ops.Children.Add(B("读取 TXT",()=>{var d=new Microsoft.Win32.OpenFileDialog{Filter="仓库列表|*.txt"};if(d.ShowDialog()==true)input.Text=File.ReadAllText(d.FileName);}));
 ops.Children.Add(B("批量添加",()=>{
 if(!CanEdit())return;
 var c=Clone(C);foreach(var id in Words(input.Text)){
 if(c.Repos.Any(x=>x.Id.Equals(id,StringComparison.OrdinalIgnoreCase)))continue;
 var name=id.Split('/').Last();if(c.Repos.Any(x=>x.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))name=id.Replace('/','-');
 c.Repos.Add(new(){Id=id,Name=name});}
 SystemTasks.Check(c);E.C=c;Save();w.Close();},true));w.ShowDialog();
 }
 void Theme(){
 SyncTheme(C.EffectiveDark);Layout();Page(3);}
 void Settings(){
 subtitle.Text="修改后请保存，系统任务会随设置同步";
 var root=Input(C.Root);root.ToolTip=C.Base;
 var daily=Check("每日定时检查",C.Daily);var startup=Check("登录后启动",C.Startup);var hide=Check("启动到托盘",C.Hidden);var catchup=Check("错过后补执行",C.CatchUp);
 var auto=Check("检查时自动下载",C.Auto);var notify=Check("完成后通知",C.Notify);var dark=Combo(C.FollowSystem?2:C.Dark?1:0,"浅色","深色","跟随系统");
 var times=Input(C.Times);var modes=new[]{3,1,4,0,2};var layout=Combo(Array.IndexOf(modes,C.Layout),"平台 / 软件名（推荐）","软件名 / 平台","平台（集中存放）","软件名（旧版）","软件名 / 版本 / 平台（旧版）");var rename=Check("统一重命名",C.Rename);
 var keep=Input(C.Keep+"");var parallel=Input(C.Parallel+"");var limit=Input(C.Limit+"");var retry=Input(C.Retry+"");var timeout=Input(C.Timeout+"");
 var proxy=Input(C.Proxy);var token=new PasswordBox{Margin=new(3),MinHeight=34};var clear=Check("移除已保存的 Token",false);
 var update=Input(C.UpdateRepo);var key=Input(C.PublicKey,4);
 var space=T("",13,Muted);var enginePanel=EngineSettings(out var readEngine);
 Config Read(){
 var c=Clone(C);c.Root=root.Text.Trim();c.Daily=daily.IsChecked==true;c.Startup=startup.IsChecked==true;c.Hidden=hide.IsChecked==true;c.CatchUp=catchup.IsChecked==true;c.Auto=auto.IsChecked==true;c.Notify=notify.IsChecked==true;c.FollowSystem=dark.SelectedIndex==2;if(!c.FollowSystem)c.Dark=dark.SelectedIndex==1;
 c.Times=times.Text.Trim();c.Layout=modes[layout.SelectedIndex];c.Rename=rename.IsChecked==true;c.Keep=int.Parse(keep.Text);c.Parallel=int.Parse(parallel.Text);c.Limit=int.Parse(limit.Text);c.Retry=int.Parse(retry.Text);c.Timeout=int.Parse(timeout.Text);c.Proxy=proxy.Text.Trim();c.UpdateRepo=update.Text.Trim();c.PublicKey=key.Text.Trim();readEngine(c);SystemTasks.Check(c);return c;}
 actions.Children.Add(B("导入配置",Import));actions.Children.Add(B("导出配置",()=>{var d=new Microsoft.Win32.SaveFileDialog{FileName="ReleaseDesk.json",Filter="配置|*.json"};if(d.ShowDialog()==true){var c=Read();c.PublicKey=c.UpdateRepo="";File.WriteAllText(d.FileName,Serialize(c));}}));
 actions.Children.Add(Btn("保存设置",async()=>{
 if(!CanEdit())return;var c=Read();
 if((C.Layout!=c.Layout||C.Base!=c.Base)&&E.Files.Count>0){
 if(!await ReviewLayout(c))return;
 }
 Directory.CreateDirectory(c.Base);
 if(clear.IsChecked==true)E.Token="";else if(token.Password!="")E.Token=token.Password.Trim();
 E.C=c;E.Db.Save("config",c);E.Db.Save("registered",false);
 try{SystemTasks.Register(c);E.Db.Save("registered",true);MessageBox.Show("设置已保存，系统任务已同步。");}
 catch(Exception ex){MessageBox.Show("配置已保存，但系统任务同步失败。请检查任务计划程序服务与用户权限。\n"+ex.Message);}
 Theme();},true));
 if(E.TokenUnavailable)body.Children.Add(Box(T("原电脑的 Token 无法解密。当前使用匿名访问，请恢复加密迁移包或重新输入 Token。",14,Blue)));
 body.Children.Add(Box(Stack(Split(T("备份与迁移",17,TextColor,true),Row(B("创建迁移包",()=>PortableDialog(false),true),B("从迁移包恢复",()=>PortableDialog(true)))),T("迁移包包含已保存的设置、仓库、下载记录与日志，可选安装包和加密 Token。上方 JSON 导入导出仅用于配置。",13,Muted))));
 var resolvedRoot=T("",12,Blue);void PreviewRoot(){try{resolvedRoot.Text="实际目录    "+(string.IsNullOrWhiteSpace(root.Text)?Path.Combine(Home,"Downloads"):DevicePaths.Here().Resolve(root.Text));}catch(Exception ex){resolvedRoot.Text=ex.Message;}}
 root.TextChanged+=(_,_)=>PreviewRoot();PreviewRoot();
 body.Children.Add(Box(Stack(T("下载与存储",17,TextColor,true),T("根目录留空时使用程序旁的 Downloads 文件夹。",13,Muted),
 Split(root,B("浏览…",()=>{var d=new Microsoft.Win32.OpenFolderDialog();if(d.ShowDialog()==true)root.Text=d.FolderName;})),Row(B("随程序移动",()=>root.Text=@".\Downloads"),B("系统下载目录",()=>root.Text="%DOWNLOADS%")),resolvedRoot,T(@"支持 .\相对目录、%APPDIR%、%DOWNLOADS%、%USERPROFILE%、%DOCUMENTS% 和 %DESKTOP%。",12,Muted),
 T(@"独立目录及明确设置为不分平台的仓库保留原规则。迁移按钮只保存根目录与目录结构。",12,Muted),
 Row(Btn("预览并迁移安装包",async()=>{
 if(!CanEdit())return;
 var target=Clone(C);target.Root=root.Text.Trim();target.Layout=modes[layout.SelectedIndex];SystemTasks.Check(target);
 await ReviewLayout(target);
 },true),Field("目录结构",layout,240)),Row(Field("保留版本数 · 0 为全部",keep,170),rename),
 Row(Btn("清理重复文件",()=>LocalTools(true)),Btn("统计目录占用",async()=>{var path=Read().Base;space.Text="正在统计…";space.Text=await Task.Run(()=>Size(new DirectoryInfo(path).EnumerateFiles("*",new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint}).Sum(f=>f.Length)));}),space))));
 body.Children.Add(Box(Stack(T("计划与外观",17,TextColor,true),Field("每日时间  ·  例如 08:00, 18:30",times),Row(daily,catchup,startup,hide),Row(auto,notify,Field("颜色模式",dark,175)),T("关闭窗口会最小化到托盘。退出请使用托盘菜单。",12,Muted))));
 body.Children.Add(enginePanel);
 body.Children.Add(Box(Stack(T("下载与网络",17,TextColor,true),Row(Field("并发数 1–16",parallel,132),Field("单任务 KB/s · 0 不限",limit,170),Field("重试 0–20",retry,120),Field("超时秒数 5–3600",timeout,158)),
 Field("代理 · 留空跟随系统，direct 直连，或输入 HTTP / HTTPS / SOCKS5 地址",proxy),
 Field("GitHub Token · 仅供 API 查询，留空不修改，使用 Windows 当前用户加密",token),
 Row(clear,Btn("刷新 API 额度",async()=>{await E.RefreshQuota();Tick();MessageBox.Show(E.QuotaText);}),Btn("测试网络",async()=>{using var c=E.Client(Read());await E.RefreshQuota(Read());Tick();using var web=await c.GetAsync("https://github.com",HttpCompletionOption.ResponseHeadersRead);web.EnsureSuccessStatusCode();MessageBox.Show("GitHub 和 API 连接正常");})))));
 body.Children.Add(Box(Stack(T("ReleaseDesk  "+Official.Label,17,TextColor,true),T("新配置默认使用 sadinrain/ReleaseDesk。清空仓库可关闭自身更新。只使用可信的仓库与公钥。每日任务会检查并在退出时更新。配置导出不含 Token 和应用更新来源。",13,Muted),B("使用官方更新源",()=>{update.Text=Official.Repo;key.Text=Official.PublicKey;}),Field("应用更新仓库  ·  owner/repo",update),Field("RSA 公钥  ·  PEM 格式",key),Btn("使用已保存的配置检查应用更新",async()=>MessageBox.Show(await Upgrade())))));
 }
 void Import(){
 if(!CanEdit())return;
 var d=new Microsoft.Win32.OpenFileDialog{Filter="配置|*.json"};if(d.ShowDialog()!=true)return;
 var c=JsonSerializer.Deserialize<Config>(File.ReadAllText(d.FileName));c.UpdateRepo=C.UpdateRepo;c.PublicKey=C.PublicKey;SystemTasks.Check(c);
 if(MessageBox.Show($"替换现有配置和仓库列表？共 {c.Repos.Count} 个仓库。\n下载目录：{c.Base}\n请在导入后保存设置以同步系统任务。","导入配置",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
 E.C=c;E.Db.Save("config",c);E.Db.Save("registered",false);Theme();
 }
}
