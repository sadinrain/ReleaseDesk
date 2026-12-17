global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Threading;
global using Forms=System.Windows.Forms;
using Microsoft.Win32;
using System.Globalization;
using System.Security.Principal;

static class SystemTasks {
 public static string Id=>"ReleaseDesk-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Home.ToUpperInvariant())))[..12];
 public static TimeOnly[] Times(Config c)=>Words(c.Times).Select(x=>TimeOnly.ParseExact(x,"HH:mm",CultureInfo.InvariantCulture)).Distinct().Order().ToArray();
 public static DateTime Next(Config c)=>Times(c).Select(x=>DateTime.Today+x.ToTimeSpan()).Select(d=>d<=DateTime.Now?d.AddDays(1):d).Min();
 public static void Check(Config c){
 if(c.Connections is <1 or >16||c.Splits is <1 or >64||c.MinSplit is <1 or >1024||c.GlobalLimit<0)throw new Exception("引擎设置范围：连接数 1–16，段数 1–64，最小分段 1–1024 MiB，限速不能为负数");
 if(c.Root==null||c.UpdateRepo==null||c.PublicKey==null||c.Proxy==null||!Path.IsPathFullyQualified(c.Base)||c.Keep<0||c.Parallel is <1 or >16||c.Timeout is <5 or >3600||c.Limit<0||c.Retry is <0 or >20||c.Layout is <0 or >4)throw new Exception("请检查目录及数值范围");
 if(Times(c).Length is 0 or >40)throw new Exception("请设置 1 至 40 个时间，格式为 HH:mm");
 if(c.Proxy!=""&&c.Proxy!="direct"&&(!Uri.TryCreate(c.Proxy,UriKind.Absolute,out var u)||!(u.Scheme is "http" or "https" or "socks5")||u.UserInfo!=""))throw new Exception("请使用无密码代理地址，例如 http://127.0.0.1:7890");
 if(c.UpdateRepo!=""&&!Valid(c.UpdateRepo))throw new Exception("更新仓库格式有误");
 if(c.Repos.GroupBy(r=>r.Id,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1)||c.Repos.GroupBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new Exception("仓库地址或软件名称重复");
 foreach(var r in c.Repos){
 if(r.Include==null||r.Exclude==null||r.Ext==null||r.Manual!=""||!Valid(r.Id)||string.IsNullOrWhiteSpace(r.Name)||Safe(r.Name)!=r.Name||r.Android is <0 or >5||r.Windows is <0 or >3||r.Kind is <0 or >2)throw new Exception("仓库或文件夹名称无效");
 _=c.Location(r);_=new Regex(r.Pattern);_ = Words(r.Include);_=Words(r.Exclude);_=Words(r.Ext);_=Words(r.Manual);
 }
 }
 public static void Register(Config c,bool test=false){
 Check(c);
 using var run=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
 if(c.Startup)run.SetValue(Id,$"\"{Environment.ProcessPath}\" --startup");else run.DeleteValue(Id,false);
 dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));service.Connect();
 dynamic folder=service.GetFolder(@"\");
 if(!c.Daily){try{folder.DeleteTask(Id,0);}catch(FileNotFoundException){}return;}
 dynamic task=service.NewTask(0);
 task.RegistrationInfo.Description="ReleaseDesk 每日检查 GitHub 软件更新";
 task.Settings.StartWhenAvailable=c.CatchUp;task.Settings.DisallowStartIfOnBatteries=false;task.Settings.StopIfGoingOnBatteries=false;
 task.Settings.ExecutionTimeLimit="PT0S";task.Settings.MultipleInstances=2;
 foreach(var t in Times(c)){
 dynamic trigger=task.Triggers.Create(2);
 trigger.StartBoundary=(DateTime.Today.AddDays(test?1:0)+t.ToTimeSpan()).ToString("yyyy-MM-ddTHH:mm:ss",CultureInfo.InvariantCulture);
 trigger.DaysInterval=(short)1;
 }
 dynamic action=task.Actions.Create(0);action.Path=Environment.ProcessPath;action.Arguments="--scheduled";action.WorkingDirectory=Home;
 folder.RegisterTaskDefinition(Id,task,6,WindowsIdentity.GetCurrent().Name,null,3);
 }
 public static async Task<string> Update(Engine e){
 var c=e.C;
 if(c.UpdateRepo==""||c.PublicKey=="")return "尚未配置应用更新仓库及 RSA 公钥";
 using var rsa=RSA.Create();rsa.ImportFromPem(c.PublicKey);
 var l=await e.Fetch(new Repo{Id=c.UpdateRepo});
 if(!Version.TryParse(l.tag_name.TrimStart('v','V'),out var v))throw new Exception("版本号应为 v1.2.3 格式");
 if(v<=Official.Version)return "ReleaseDesk 已是最新";
 var a=l.assets.Single(x=>x.name=="ReleaseDesk.exe");var sig=l.assets.Single(x=>x.name=="ReleaseDesk.exe.sig");
 string tmp=Path.Combine(Data,"pending.exe"),signature=tmp+".sig";
 await e.StreamFile(a,tmp,new());await e.StreamFile(sig,signature,new());
 using(var file=File.OpenRead(tmp)){
 if(!rsa.VerifyData(file,File.ReadAllBytes(signature),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))throw new Exception("应用签名无效");}
 if(new Version(FileVersionInfo.GetVersionInfo(tmp).FileVersion).ToString(3)!=v.ToString(3))throw new Exception("文件版本不符");
 File.Move(tmp,Path.Combine(Data,"verified.exe"),true);
 return $"已验证 {v}，退出时应用更新";
 }
 public static void Apply(int pid){
 try{Process.GetProcessById(pid).WaitForExit(30000);}catch(ArgumentException){}
 var parent=Directory.GetParent(Path.TrimEndingDirectorySeparator(Home)).FullName;
 var path=Path.Combine(parent,"ReleaseDesk.exe");
 if(!File.Exists(path)||Path.GetFileName(Path.TrimEndingDirectorySeparator(Home))!="Data")return;
 File.Copy(Environment.ProcessPath,path+".next",false);File.Move(path+".next",path,true);
 }
}
class Program {
 [STAThread] static void Main(string[] args){
 if(args.Length==2&&args[0]=="--apply"){SystemTasks.Apply(int.Parse(args[1]));return;}
 bool workspace=args.Contains("--test-workspace");bool settings=args.Contains("--test-settings");bool engines=args.Contains("--test-engines");bool preview=args.Contains("--screenshots");bool portable=args.Contains("--test-portable");bool api=args.Contains("--test-api");bool index=args.Contains("--test-index");bool local=args.Contains("--test-locations");bool test=workspace||settings||engines||preview||portable||api||index||local||args.Contains("--test");
 if(test)Home=Path.Combine(Path.GetTempPath(),"ReleaseDesk-"+Guid.NewGuid());
 try{
 using var mutex=new Mutex(true,SystemTasks.Id,out bool first);
 bool scheduled=args.Contains("--scheduled");
 using var ev=new EventWaitHandle(false,EventResetMode.AutoReset,SystemTasks.Id+"-check");
 using var show=new EventWaitHandle(false,EventResetMode.AutoReset,SystemTasks.Id+"-show");
 if(!first){if(scheduled)ev.Set();else if(!args.Contains("--startup"))show.Set();return;}
 var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
 app.DispatcherUnhandledException+=(_,a)=>{MessageBox.Show(a.Exception.Message,"ReleaseDesk");a.Handled=true;};
 var e=new Engine();
 app.Resources.MergedDictionaries.Add(new Wpf.Ui.Markup.ThemesDictionary{Theme=e.C.EffectiveDark?Wpf.Ui.Appearance.ApplicationTheme.Dark:Wpf.Ui.Appearance.ApplicationTheme.Light});
 app.Resources.MergedDictionaries.Add(new Wpf.Ui.Markup.ControlsDictionary());
 var w=new Desk(e);
 app.MainWindow=w;
 bool hidden=scheduled||args.Contains("--startup")&&e.C.Hidden;
 if(!hidden)w.Show();
 var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 DateTimeOffset retryQuota=DateTimeOffset.MinValue;timer.Tick+=async(_,_)=>{
 w.FollowColors();
 if(show.WaitOne(0))w.Reveal();
 if(!test&&!scheduled&&!e.Busy&&!e.LocalOnly&&e.NeedsQuotaRefresh&&DateTimeOffset.UtcNow>=retryQuota){
 retryQuota=DateTimeOffset.UtcNow.AddMinutes(5);
 try{await e.RefreshQuota(automatic:true);}catch(Exception ex){e.Log("额度刷新",ex.Message);}
 }
 if(!e.Busy&&ev.WaitOne(0))await w.Scan(true);
 w.Tick();
 };timer.Start();
 app.Startup+=async(_,_)=>{
 if(test){try{if(workspace)await w.TestWorkspace();else if(settings)await w.TestSettings();else if(engines)await w.TestEngines();else if(preview)w.Screenshots();else if(portable)await w.TestPortable();else if(api)await w.TestApi();else if(index)await w.TestIndex();else if(local)await w.TestLocations();else await w.Test();File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"test.txt"),"OK\n"+Home);}catch(Exception ex){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"test.txt"),ex.ToString());Environment.ExitCode=1;}app.Shutdown();return;}
 if(!scheduled){try{await e.RefreshQuota(automatic:true);w.Tick();}catch(Exception ex){e.Log("API 额度",ex.Message);}} if(scheduled){await w.Scan(true);if(!w.IsVisible){if(e.C.Notify)await Task.Delay(3500);if(!w.IsVisible&&!e.Busy)app.Shutdown();}}
 };
 app.Run();w.Tray.Dispose();e.Db.Dispose();
 if(w.Install){
 var verified=Path.Combine(Data,"verified.exe");
 using var image=File.OpenRead(verified);
 using var signing=RSA.Create();signing.ImportFromPem(e.C.PublicKey);
 if(!signing.VerifyData(image,File.ReadAllBytes(Path.Combine(Data,"pending.exe.sig")),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))throw new Exception("更新包发生变化，已取消更新");
 Process.Start(verified,"--apply "+Environment.ProcessId);
 }
 }catch(Exception ex){
 if(test)File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"test.txt"),ex.ToString());
 else MessageBox.Show(ex.Message,"ReleaseDesk 无法启动");Environment.ExitCode=1;}
 }
}
