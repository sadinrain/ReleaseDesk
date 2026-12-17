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
 preferences=null;SyncTheme(C.EffectiveDark);Layout();Page(3);}
}
