partial class Desk {
 Border EngineSettings(out Action<Config> save){
 var mode=Combo(C.UseAria?0:1,"aria2 · 多连接","HttpClient · 内置");
 var connections=Input(C.Connections.ToString());
 var splits=Input(C.Splits.ToString());
 var minimum=Input(C.MinSplit.ToString());
 var global=Input(C.GlobalLimit.ToString());
 var fallback=Check("aria2 异常时回退 HttpClient",C.AutoFallback);
 var resume=Check("断点续传",C.Resume);
 var checksum=Check("aria2 额外校验 SHA-256",C.AriaCheck);
 var status=T("",13,Blue);var location=T("",12,Muted);
 void Display(){
 var choice=E.Choice;
 location.Text=choice.File;
 status.Text=(choice.File==Engine.Builtin?"内置":"自选")+" aria2 "+choice.Version+"   ·   "+
 (File.Exists(choice.File)?"启动前校验":"文件缺失");
 }
 Display();
 save=cfg=>{
 cfg.UseAria=mode.SelectedIndex==0;cfg.AutoFallback=fallback.IsChecked==true;
 cfg.Resume=resume.IsChecked==true;cfg.AriaCheck=checksum.IsChecked==true;
 cfg.Connections=int.Parse(connections.Text);cfg.Splits=int.Parse(splits.Text);
 cfg.MinSplit=int.Parse(minimum.Text);cfg.GlobalLimit=int.Parse(global.Text);
 };
 async Task Manage(Func<Task<string>> operation){
 if(!CanEdit())return;
 E.Busy=true;status.Text="正在检查…";
 try{var result=await operation();Display();status.Text+="   ·   "+result;}
 catch(Exception ex){Display();status.Text+="   ·   "+ex.Message;}
 finally{E.Busy=false;}
 }
 var actions=Row(Btn("检测引擎",()=>Manage(async()=>"RPC 正常 · "+await E.InspectEngine(E.Choice,true))),
 Btn("检查更新",()=>Manage(async()=>{
 var latest=await E.Fetch(new Repo{Id="aria2/aria2"},fresh:true);
 var version=latest.tag_name.Replace("release-","").TrimStart('v');
 if(!Version.TryParse(version,out var remote))return "无法解析版本号";
 if(Version.TryParse(E.Choice.Version,out var current)&&remote<=current&&File.Exists(E.Choice.File)){
 await E.InspectEngine(E.Choice,false);return "已是最新";
 }
 var zip=latest.assets.FirstOrDefault(a=>a.name.Contains("win-64bit")&&a.name.EndsWith(".zip"));
 if(zip==null||version!=Engine.AriaVersion&&zip.digest?.StartsWith("sha256:")!=true){
 Open("https://github.com/aria2/aria2/releases/latest");return "缺少校验信息，请核实后选择外部引擎";
 }
 if(MessageBox.Show(this,$"从 aria2/aria2 下载并启用 Windows x64 版 {version}？","引擎更新",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return "未更新";
 if(version==Engine.AriaVersion)await E.InstallEngine();else await E.InstallEngine(zip,version);
 return "已更新";
 })),
 Btn("选择外部引擎",()=>Manage(async()=>{
 var picker=new Microsoft.Win32.OpenFileDialog{Filter="aria2c.exe|aria2c.exe",Title="选择可信的 aria2c.exe"};
 if(picker.ShowDialog(this)!=true)return "未更改";
 if(MessageBox.Show(this,"将运行所选程序并记录 SHA-256。请仅选择可信来源。\n"+picker.FileName,"外部下载引擎",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return "未更改";
 await E.SelectExternal(picker.FileName);mode.SelectedIndex=0;return "外部引擎已验证";
 })),
 Btn("恢复默认引擎",()=>Manage(async()=>{
 await E.InstallEngine();mode.SelectedIndex=0;return "已选择内置版本";
 })));
 return Box(Stack(Split(T("下载引擎",17,TextColor,true),mode),
 Row(Field("每服连接数 1–16",connections,150),Field("分段数 1–64",splits,130),Field("最小分段 MiB",minimum,135),Field("全局 KB/s · 0 不限",global,165)),
 Row(resume,fallback,checksum),T("引擎共用下方代理设置。SOCKS5 和 HTTPS 代理需要 HttpClient。来源提供的 SHA-256 始终由主程序复核。",12,Muted),
 status,location,actions,T("引擎文件选择立即生效，仅保留在本机。下载模式和限速请保存设置。",12,Muted)));
 }
}
