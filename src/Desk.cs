using System.Windows.Media.Imaging;
using System.Windows.Input;
using Microsoft.Win32;
using Wpf.Ui.Appearance;
partial class Desk:Window {
 Engine E; Config C=>E.C;
 public Forms.NotifyIcon Tray=new();
 public bool Install;
 bool exit;
 int page;
 StackPanel body=new(),nav=new();
 TextBlock footer=new(),title=new();
 WrapPanel actions=new();
 ScrollViewer scroll=new();

 Brush ColorOf(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex);
 TextBlock T(string s,double size=14,Brush brush=null,bool bold=false)=>new(){Text=s,FontSize=size,Foreground=brush??TextColor,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new(3,4,3,4),VerticalAlignment=VerticalAlignment.Center};
 StackPanel Stack(params UIElement[] list){var p=new StackPanel();foreach(var i in list)p.Children.Add(i);return p;}
 WrapPanel Row(params UIElement[] list){var p=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};foreach(var i in list)p.Children.Add(i);return p;}
 DockPanel Split(UIElement left,UIElement right){
 var p=new DockPanel();DockPanel.SetDock(right,Dock.Right);p.Children.Add(right);p.Children.Add(left);return p;}
 Border Box(UIElement child,int pad=16)=>new(){Background=Paper,CornerRadius=new(12),Padding=new(pad),Margin=new(0,0,0,10),Child=child};
 async Task Guard(Func<Task> act){try{await act();}catch(Exception ex){MessageBox.Show(ex.Message,"ReleaseDesk");}}
 Button Btn(string s,Func<Task> action,bool primary=false){
 var b=new Button{Content=s,Padding=new(14,8,14,8),Margin=new(3),Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center,MinHeight=34};
 b.Template=ButtonSkin;b.Foreground=TextColor;b.Background=Paper;b.BorderBrush=ButtonEdge;b.BorderThickness=new(1);b.HorizontalContentAlignment=HorizontalAlignment.Center;
 if(primary){b.BorderThickness=new(0);b.Background=ColorOf("#225CD2");b.Foreground=Brushes.White;}
 b.Click+=async(_,_)=>{b.IsEnabled=false;await Guard(action);b.IsEnabled=true;};return b;}
 Button B(string s,Action a,bool primary=false)=>Btn(s,()=>{a();return Task.CompletedTask;},primary);
 TextBox Input(string s="",int lines=1)=>new(){Text=s,Margin=new(3,3,3,9),MinHeight=34,Height=lines==1?double.NaN:lines*24,AcceptsReturn=lines>1,TextWrapping=lines>1?TextWrapping.Wrap:TextWrapping.NoWrap,VerticalScrollBarVisibility=lines>1?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden};
 CheckBox Check(string s,bool on)=>new(){Content=s,IsChecked=on,Margin=new(4,6,15,6)};
 ComboBox Combo(int index,params string[] items)=>new(){ItemsSource=items,SelectedIndex=index,MinWidth=150,Margin=new(3,3,8,10),MinHeight=34};
 StackPanel Field(string label,FrameworkElement input,double width=0){var p=Stack(T(label,13,Muted),input);if(width>0)p.Width=width;return p;}
 void Open(string path){
 if(path.StartsWith("https://github.com/",StringComparison.OrdinalIgnoreCase))Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
 else if(Directory.Exists(path))Process.Start(new ProcessStartInfo("explorer.exe"){ArgumentList={path}});
 else throw new Exception("目录不存在或链接不可用");}
 void Folder(Repo r=null){
 if(r!=null&&C.PlatformFirst(r)){
 var menu=new ContextMenu();
 foreach(var platform in new[]{"Android","Windows"}){
 var dir=C.PackageDir(r,"",platform);
 var item=new MenuItem{Header=platform+"    "+dir};
 item.Click+=async(_,_)=>await Guard(()=>{Directory.CreateDirectory(dir);Open(dir);return Task.CompletedTask;});
 menu.Items.Add(item);
 }
 menu.IsOpen=true;return;
 }
 string p=r==null?C.Base:C.Location(r);Directory.CreateDirectory(p);Open(p);}
 public Desk(Engine engine){
 E=engine;Palette(C.EffectiveDark);Title="ReleaseDesk   ·   GitHub 软件管理";Width=1100;Height=760;MinWidth=880;MinHeight=600;WindowStartupLocation=WindowStartupLocation.CenterScreen;
 FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=14;
 var m=new Forms.ContextMenuStrip();
 m.Items.Add("打开 ReleaseDesk",null,(_,_)=>Reveal());
 m.Items.Add("检查更新",null,async(_,_)=>await Guard(()=>Scan(false)));
 m.Items.Add("退出",null,(_,_)=>Quit());
 Icon=BitmapFrame.Create(new Uri("pack://application:,,,/ReleaseDesk.ico"));Tray.Icon=new System.Drawing.Icon(Application.GetResourceStream(new Uri("pack://application:,,,/ReleaseDesk.ico")).Stream,16,16);Tray.Text="ReleaseDesk";Tray.ContextMenuStrip=m;Tray.DoubleClick+=(_,_)=>Reveal();Tray.Visible=true;
 Closing+=(_,a)=>{if(!exit){a.Cancel=true;Hide();}};
 E.Refresh=RefreshWork;
 Layout();Page(0);
 }
 async void Quit(){
 if(E.Busy){MessageBox.Show("任务正在运行，请先取消或等待完成。");return;}
 try{if(await LeavePreferences()){exit=true;Application.Current.Shutdown();}}catch(Exception ex){MessageBox.Show(this,ex.Message,"ReleaseDesk");}}
 public void Reveal(){Show();WindowState=WindowState.Normal;Activate();}
 void Layout(){
 Background=Bg;Foreground=TextColor;
 var main=new DockPanel();
 nav=new StackPanel();
 var logo=new Image{Source=new BitmapImage(new Uri("pack://application:,,,/Logo.png")),Width=43,Height=43,Margin=new(3,0,8,0)};
 var brand=Row(logo,Stack(T("ReleaseDesk",17,TextColor,true),T("GITHUB  /  "+Official.Label,10,Muted)));brand.Margin=new(0,8,0,36);
 var side=new DockPanel{Width=196,Background=Paper};
 var openFolder=B("打开下载目录",()=>Folder());openFolder.HorizontalAlignment=HorizontalAlignment.Stretch;
 var bottom=Stack(openFolder,footer=T("",12,Muted));footer.HorizontalAlignment=HorizontalAlignment.Center;bottom.Margin=new(15,16,10,20);DockPanel.SetDock(bottom,Dock.Bottom);side.Children.Add(bottom);
 var menu=Stack(brand,nav);menu.Margin=new(13,20,12,0);side.Children.Add(menu);main.Children.Add(side);
 var content=new DockPanel{Margin=new(26,25,24,15)};
 title=T("",26,TextColor,true);title.Margin=new(0);actions=new();
 mainHeader=Split(title,actions);mainHeader.Margin=new(0,0,6,12);DockPanel.SetDock(mainHeader,Dock.Top);content.Children.Add(mainHeader);
 settingsTop=new();DockPanel.SetDock(settingsTop,Dock.Top);content.Children.Add(settingsTop);
 body=new();scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new(0,0,6,0)};
 content.Children.Add(scroll);main.Children.Add(content);Content=main;
 }
 bool CanEdit(){if(!E.Busy)return true;MessageBox.Show("请等待当前检查或下载完成。");return false;}
 void Page(int i){
 if(i!=3){preferences=null;SyncTheme(C.EffectiveDark);}
 settingsTop.Children.Clear();mainHeader.Visibility=i==3?Visibility.Collapsed:Visibility.Visible;
 if(page<3)offsets[page]=scroll.VerticalOffset;
 page=i;nav.Children.Clear();actions.Children.Clear();body.Children.Clear();scroll.ScrollToTop();ResetWorkspace();
 string[] names={"软件管理","下载任务","更新记录","偏好设置"};
 string[] icons={"\uE71D","\uE896","\uE81C","\uE713"};
 for(int j=0;j<names.Length;j++){
 int k=j;var b=Btn(names[j],async()=>{if(k==3&&page==3)return;if(await LeavePreferences())Page(k);});b.HorizontalContentAlignment=HorizontalAlignment.Left;b.HorizontalAlignment=HorizontalAlignment.Stretch;
 b.BorderThickness=new(0);b.Background=j==i?Tint:Brushes.Transparent;
 var icon=T(icons[j],17,j==i?Blue:Muted);icon.FontFamily=new FontFamily("Segoe MDL2 Assets");icon.Margin=new(0,0,13,0);
 var caption=Row(icon,T(names[j],14,j==i?Blue:TextColor,j==i));
 if(j==1){taskCount=Label("",12,Blue,true);taskCount.Margin=new(9,0,0,0);caption.Children.Add(taskCount);}
 b.Content=caption;nav.Children.Add(b);}
 title.Text=names[i];
 if(i==3)Settings();
 else{BuildWorkspace();scroll.ScrollToVerticalOffset(offsets[i]);}
 Tick();
 }
 public void Tick(){
 footer.Text=E.Busy?"●  正在处理任务":!E.Db.Read("registered",false)?"首次使用请保存设置\n以启用系统定时任务":C.Daily?"下次检查  "+SystemTasks.Next(C).ToString("MM-dd  HH:mm"):"每日检查已关闭";
 footer.Foreground=Muted;UpdateWorkMeters();
 }
 Dictionary<string,BitmapImage> icons=new();
 HashSet<string> loading=new();
 async Task Avatar(string id,Image target){
 try{
 string owner=id.Split('/')[0];
 if(!icons.ContainsKey(owner)){
 if(!loading.Add(owner)){
 while(loading.Contains(owner))await Task.Delay(150);
 if(icons.TryGetValue(owner,out var cached))target.Source=cached;
 return;
 }
 try{
 var cache=Path.Combine(Data,owner+".png");
 if(!File.Exists(cache)||new FileInfo(cache).Length==0){
 if(E.LocalOnly||E.Paused)return;using var c=E.Client();c.MaxResponseContentBufferSize=2_000_000;
 var bytes=await c.GetByteArrayAsync("https://github.com/"+owner+".png?size=80");await File.WriteAllBytesAsync(cache,bytes);}
 using var stream=File.OpenRead(cache);var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.DecodePixelWidth=80;img.StreamSource=stream;img.EndInit();img.Freeze();icons[owner]=img;
 }finally{loading.Remove(owner);}
 }
 target.Source=icons[owner];
 }catch{}
 }
 void Save(){E.Db.Save("config",C);ResetLibrary();Page(0);}
 public async Task Scan(bool scheduled,bool download=false){
 if(E.Busy){if(!scheduled)MessageBox.Show(this,"当前正在处理任务。","检查更新");return;}
 try{
 await E.Run(C.Repos.Where(r=>r.Enabled),download||C.Auto,fresh:scheduled);
 if(scheduled&&C.UpdateRepo!=""&&!E.Busy){
 try{await Upgrade();}catch(Exception ex){E.Log("ReleaseDesk",ex.Message);}}
 if(C.Notify&&C.Repos.Count>0)Tray.ShowBalloonTip(4000,"ReleaseDesk",$"成功下载 {E.Downloaded} 个文件，{C.Repos.Count(r=>r.Enabled&&Engine.Problem(E.State.GetValueOrDefault(r.Id)))} 个仓库需要查看。",Forms.ToolTipIcon.Info);
 }catch(Exception ex){E.Log("检查异常",ex.Message);}
 }
 async Task<string> Upgrade(){
 if(E.Busy)throw new Exception("请等待当前任务完成");
 E.Busy=true;try{var msg=await SystemTasks.Update(E);Install=msg.Contains("退出时");E.Log("ReleaseDesk",msg);return msg;}finally{E.Busy=false;}}
}
