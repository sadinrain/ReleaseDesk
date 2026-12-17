partial class Desk {
 sealed partial class Prefs {
  internal TextBlock engineStatus;
  int inspectId;
  internal async Task RefreshEngine(){
   var id=++inspectId;
   var choice=defaultEngine?new EngineChoice(Engine.Builtin,Engine.AriaHash,Engine.AriaVersion):E.Choice;
   string prefix=(choice.File==Engine.Builtin?"内置":"自选")+" aria2 "+choice.Version+"   ·   ";
   enginePath.Text=choice.File;engineStatus.ToolTip=choice.File;
   engineStatus.Text=prefix+"正在校验…";
   try{
    await E.InspectEngine(choice,false);
    if(id==inspectId)engineStatus.Text=prefix+"文件可用   ·   SHA-256 通过";
   }catch(Exception ex){if(id==inspectId)engineStatus.Text=prefix+"不可用   ·   "+ex.Message;}
  }
  async Task UpdateStatus(Func<Task<string>> action){
   if(!d.CanEdit())return;
   if(defaultEngine){MessageBox.Show(d,"请先保存或撤销恢复默认引擎的修改。");return;}
   E.Busy=true;inspectId++;engineStatus.Text="正在处理…";
   try{
    var result=await action();
    await RefreshEngine();engineStatus.Text+="   ·   "+result;
   }catch(Exception ex){engineStatus.Text="操作失败   ·   "+ex.Message;}
   finally{E.Busy=false;}
  }
  async Task<string> UpdateEngine(){
   var latest=await E.Fetch(new Repo{Id="aria2/aria2"},fresh:true);
   var version=latest.tag_name.Replace("release-","").TrimStart('v');
   if(!Version.TryParse(version,out var remote))return "无法解析版本号";
   if(Version.TryParse(E.Choice.Version,out var current)&&remote<=current&&File.Exists(E.Choice.File)){
   await E.InspectEngine(E.Choice,false);return "已是最新";
   }
   var zip=latest.assets.FirstOrDefault(a=>a.name.Contains("win-64bit")&&a.name.EndsWith(".zip"));
   if(zip==null||version!=Engine.AriaVersion&&zip.digest?.StartsWith("sha256:")!=true){
   d.Open("https://github.com/aria2/aria2/releases/latest");return "缺少校验信息，请核实后选择外部引擎";
   }
   if(MessageBox.Show(d,$"从 aria2/aria2 下载并启用 Windows x64 版 {version}？","引擎更新",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return "未更新";
   if(version==Engine.AriaVersion)await E.InstallEngine();else await E.InstallEngine(zip,version);
   return "已更新";

  }
  StackPanel EngineTab(){
   engineStatus=Label("正在校验…",13,d.Blue);engineStatus.Margin=new(0,12,0,7);
   var extra=More("连接、分段与校验",
    Setting("每个服务器连接数","1–16",Number("连接数",Draft.Connections,1,16,n=>Draft.Connections=n),"多线程"),
    Setting("分段数","1–64",Number("分段数",Draft.Splits,1,64,n=>Draft.Splits=n)),
    Setting("最小分段","1–1024 MiB",Number("最小分段",Draft.MinSplit,1,1024,n=>Draft.MinSplit=n,"MiB")),
    Setting("额外校验 SHA-256","主程序始终复核发布者提供的摘要。",Toggle(Draft.AriaCheck,x=>Draft.AriaCheck=x)));
   var fallback=Toggle(Draft.AutoFallback,x=>Draft.AutoFallback=x);
   var mode=Choice(Draft.UseAria?0:1,new[]{"aria2 · 多连接","HttpClient · 内置"},i=>{
    Draft.UseAria=i==0;fallback.IsEnabled=Draft.UseAria;
   });
   fallback.IsEnabled=Draft.UseAria;
   var manage=More("引擎来源与路径",
    Setting("引擎文件","仅当前电脑生效，选择文件或恢复内置版本会立即生效。",
     d.Row(d.Btn("选择外部引擎",()=>UpdateStatus(async()=>{
      var picker=new Microsoft.Win32.OpenFileDialog{Filter="aria2c.exe|aria2c.exe",Title="选择可信的 aria2c.exe"};
      if(picker.ShowDialog(d)!=true)return "未更改";
      if(MessageBox.Show(d,"将运行所选程序并记录 SHA-256，仅选择可信来源。\n"+picker.FileName,"外部下载引擎",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return "未更改";
      await E.SelectExternal(picker.FileName);defaultEngine=false;mode.SelectedIndex=0;Changed();return "已验证";
     })),d.Btn("恢复内置版本",()=>UpdateStatus(async()=>{
      await E.InstallEngine();defaultEngine=false;mode.SelectedIndex=0;Changed();return "已恢复";
     }))),"外部引擎 默认引擎",enginePath=Label(E.Choice.File,12,d.Muted)));
   return d.Stack(
    Group("\uE896","下载方式",Card(
     Setting("首选引擎","所有引擎使用「网络与 GitHub」中的代理。",mode,"aria2 HttpClient"),
     Setting("aria2 异常时自动切换至 HttpClient","",fallback,"备用 回退"),
     Setting("断点续传","",Toggle(Draft.Resume,x=>Draft.Resume=x)))),
    Group("\uE9E9","速度与并发",Card(
     Setting("同时下载的任务数","1–16",Number("并发数",Draft.Parallel,1,16,n=>Draft.Parallel=n),"并发"),
     Setting("全局限速","0 表示不限速。",Number("全局限速",Draft.GlobalLimit,0,int.MaxValue,n=>Draft.GlobalLimit=n,"KB/s"),"带宽"),
     More("更多下载参数",
      Setting("单任务限速","0 表示不限速。",Number("单任务限速",Draft.Limit,0,int.MaxValue,n=>Draft.Limit=n,"KB/s")),
      Setting("失败重试","0–20 次",Number("重试",Draft.Retry,0,20,n=>Draft.Retry=n,"次")),
      Setting("超时","5–3600 秒",Number("超时",Draft.Timeout,5,3600,n=>Draft.Timeout=n,"秒"))))),
    Group("\uE713","aria2 管理",Card(engineStatus,
     Setting("引擎状态","检测会启动引擎并核对 RPC 版本。",
      d.Row(d.Btn("检测引擎",()=>UpdateStatus(async()=>"RPC 正常 · "+await E.InspectEngine(E.Choice,true))),
      d.Btn("检查更新",()=>UpdateStatus(UpdateEngine))),"版本 可用 校验 RPC"),extra,manage)));
  }
  TextBlock enginePath;
 }
}
