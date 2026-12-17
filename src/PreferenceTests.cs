partial class Desk {
 public async Task TestSettings(){
  string dir=Path.Combine(AppContext.BaseDirectory,"design");
  Directory.CreateDirectory(dir);
  var report=Path.Combine(dir,"checks.txt");File.WriteAllText(report,"");
  void Expect(bool ok,string name){
   if(!ok)throw new Exception(name);
   File.AppendAllText(report,name+"\n");
  }
  async Task Capture(string name){
   UpdateLayout();
   await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
   UpdateLayout();
   var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
   bmp.Render(this);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
   encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
   using var file=File.Create(Path.Combine(dir,name+".png"));encoder.Save(file);
  }
  E.Db.Save("registered",true);
  var exe=Path.Combine(AppContext.BaseDirectory,"Engines","aria2","aria2c.exe");
  Directory.CreateDirectory(Path.GetDirectoryName(Engine.Builtin));
  File.Copy(exe,Engine.Builtin);
  C.Root=@"D:\Downloads";C.Daily=true;C.Times="08:00";
  C.Repos.Add(new Repo{Id="demo/music",Name="Music"});
  foreach(var name in new[]{"Notes","Terminal"})C.Repos.Add(new Repo{Id="example/"+name,Name=name,Custom="%DOWNLOADS%",ByPlatform=false});
  E.Token="simulated-"+Guid.NewGuid();var token=E.Token;
  var original=Serialize(C);
  Page(3);var p=preferences;
  Expect(p.Index==0&&!p.Dirty,"Saved defaults");
  for(int i=0;i<6;i++){
   p.Select(i);if(i==2)await p.Inspection;
   await Capture("tab"+i);
   Expect(body.ActualWidth<=scroll.ActualWidth+1,"Layout "+i);
  }
  p.Select(1);p.tabs[1].Focus();UpdateLayout();
  Expect(p.tabs[1].Template.FindName("ring",p.tabs[1])==null&&((Border)p.tabs[1].Parent).BorderThickness.Bottom==3,"Selected category has only the underline");
  p.structure.IsDropDownOpen=true;
  await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
  var popup=(System.Windows.Controls.Primitives.Popup)p.structure.Template.FindName("PART_Popup",p.structure);
  Expect(popup.IsOpen&&p.structure.ItemContainerGenerator.ContainerFromIndex(1) is ComboBoxItem,"Choice list opens");
  p.structure.IsDropDownOpen=false;
  p.structure.SelectedIndex=1;
  Expect(p.Dirty&&p.Example("Android").EndsWith(@"Kazumi\Android")&&C.Layout==3,"Live sample, draft isolated");
  p.Select(0);p.SetTime(null,"18:30");
  Expect(p.Draft.Times=="08:00,18:30","Add a time");
  try{p.SetTime(null,"08:00");throw new Exception("Accepted duplicate time");}catch(ArgumentException){}
  p.SetTime("08:00","06:05");p.SetTime("18:30",null);
  Expect(p.Draft.Times=="06:05","Edit and delete time");
  p.search.Text="分段数";var hit=p.Matches().First();p.Jump(hit.Target);
  await Task.Delay(350);
  await Capture("search");
  var box=p.editors["分段数"];
  Expect(p.Index==2&&box.ActualWidth>0&&box.IsDescendantOf(body),$"Search expands advanced group {p.Index} width {box.ActualWidth}");
  p.editors["分段数"].Text="65";
  Expect(p.HasErrors&&!await p.Commit(),"Inline validation prevents invalid commit");
  await Capture("invalid");
  p.editors["分段数"].Text="12";p.Select(3);p.proxyMode.SelectedIndex=2;
  p.editors["代理地址"].Text="not-a-proxy";Expect(p.HasErrors,"Invalid proxy");
  p.editors["代理地址"].Text="http://127.0.0.1:7890";Expect(!p.HasErrors,"Valid proxy");
  p.Reset(3);
  Expect(p.Draft.Proxy==""&&p.Draft.Splits==12&&p.Draft.Layout==1&&p.Draft.Times=="06:05","Per-category reset");
  p.Select(2);await p.Inspection;
  Expect(p.engineStatus.Text.Contains("SHA-256 通过"),"Engine availability and hash");
  File.AppendAllText(Engine.Builtin,"invalid");await p.RefreshEngine();
  Expect(p.engineStatus.Text.Contains("不可用"),"Tampered engine reported");
  File.Copy(exe,Engine.Builtin,true);
  p.Reset(-1);
  Expect(p.Draft.Repos.Count==3&&p.Draft.Layout==3&&p.Draft.Splits==8&&p.Draft.Root==""&&E.Token==token&&Serialize(C)==original,"All defaults preserve repositories and token");
  p.Select(1);Theme();p=preferences;
  Expect(p.Index==1&&!p.Dirty&&Serialize(C)==original,"Remember tab, undo");
  Width=880;Height=600;SyncTheme(true);
  for(int i=0;i<6;i++){p.Select(i);await Capture("compact"+i);}
  async Task CheckColumns(string name){
   p.Select(2);await p.Inspection;UpdateLayout();
   var fields=new[]{"并发数","全局限速","单任务限速","重试","超时","连接数","分段数","最小分段"}.Select(x=>p.editors[x]).ToArray();
   foreach(var field in fields){
    for(DependencyObject node=field;node!=null;node=LogicalTreeHelper.GetParent(node))
     if(node is Expander exp)exp.IsExpanded=true;
   }
   await Capture(name);
   double Left(TextBox box)=>box.TranslatePoint(new Point(),body).X;
   Expect(fields.All(x=>x.ActualWidth>0&&x.IsDescendantOf(body)&&Math.Abs(Left(x)-Left(fields[0]))<0.5&&x.TextAlignment==TextAlignment.Left&&x.HorizontalContentAlignment==HorizontalAlignment.Left),name+" numeric columns and text left-aligned");
  }
  await CheckColumns("compactNumbers");
  p.Select(0);Width=1100;Height=760;await Capture("dark");
  await CheckColumns("darkNumbers");
  p.Select(1);p.tabs[1].Focus();await Capture("darkTab");
  p.Select(2);await p.Inspection;await Capture("darkEngine");
  SyncTheme(false);await CheckColumns("lightNumbers");
  p.Draft.Root=@".\Downloads";
  p.Select(2);p.editors["并发数"].Text="5";p.SetTime(null,"21:30");
  bool registered=false;
  Expect(await p.Commit(config=>registered=config.Parallel==5&&config.Times=="08:00,21:30"),"Save staged settings");
  Expect(registered&&E.Db.Read<Config>("config",null).Parallel==5&&E.Token==token&&preferences.Index==2&&!preferences.Dirty,"Saved, reopened and preserved credentials");
  var target=Clone(C);target.Layout=1;
  await E.ApplyLayout(target,await E.PlanLayout(target),E.PreferenceData(target,null,true));
  Expect(E.Db.Read<Config>("config",null).Layout==1&&E.Choice.File==Engine.Builtin&&E.Token==token,"Atomic save and migration");
 }
}
