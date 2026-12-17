global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Text;
global using System.Text.Json;
global using System.Text.RegularExpressions;
global using System.Diagnostics;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Net;
global using System.Net.Http;
global using System.Security.Cryptography;
global using Microsoft.Data.Sqlite;
global using static Util;

partial class Config {
 public string Root {get;set;}="";
 public string Times {get;set;}="08:00";
 public bool Daily {get;set;}=true;
 public bool Startup {get;set;}=true;
 public bool Hidden {get;set;}=true;
 public bool CatchUp {get;set;}=true;
 public bool Auto {get;set;}=true;
 public bool Notify {get;set;}=true;
 public bool Dark {get;set;}
 public int Layout {get;set;}=1;
 public bool Rename {get;set;}
 public int Keep {get;set;}=1;
 public int Parallel {get;set;}=3;
 public int Limit {get;set;}
 public int Retry {get;set;}=3;
 public int Timeout {get;set;}=60;
 public string Proxy {get;set;}="";
 public string UpdateRepo {get;set;}=Official.Repo;
 public string PublicKey {get;set;}=Official.PublicKey;
 public List<Repo> Repos {get;set;}=new();
 public string Base=>string.IsNullOrWhiteSpace(Root)?Path.Combine(Home,"Downloads"):DevicePaths.Here().Resolve(Root);
}
class Repo { public string Custom {get;set;}=""; public bool? ByPlatform {get;set;}
 public string Id {get;set;}="";
 public string Name {get;set;}="";
 public bool Enabled {get;set;}=true;
 public bool Pre {get;set;}
 public int Android {get;set;}=1;
 public int Windows {get;set;}=1;
 public int Kind {get;set;}
 public string Include {get;set;}="";
 public string Exclude {get;set;}="";
 public string Ext {get;set;}="";
 public string Pattern {get;set;}="";
 public string Manual {get;set;}="";
}
record Asset(long id,string name,long size,string updated_at,string digest,string browser_download_url);
record Release(long id,string tag_name,string body,string html_url,Asset[] assets,bool draft=false);
record Pick(string Platform,Asset File);
record Entry(string Repo,string Platform,string Tag,string Key,string Path,string Hash,bool External=false);
record Log(string Date,string Name,string Message,string Url);
static class Util {
 public static string Home=AppContext.BaseDirectory;
 public static string Data=>Path.Combine(Home,"Data");
 public static JsonSerializerOptions Json=new(){WriteIndented=true,IgnoreReadOnlyProperties=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
 public static string Serialize(object o)=>JsonSerializer.Serialize(o,Json);
 public static T Clone<T>(T o)=>JsonSerializer.Deserialize<T>(Serialize(o));
 public static bool Valid(string s)=>Regex.IsMatch(s??"",@"\A[A-Za-z0-9-]+/(?!\.{1,2}$)[\w.-]+\z");
 public static string Safe(string name){
 var s=Regex.Replace(name??"", @"[<>:""/\\|?*\x00-\x1f]","_").Trim().TrimEnd('.');
 if(s.Length==0||Regex.IsMatch(s,@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)",RegexOptions.IgnoreCase))s="_"+s;
 return s;
 }
 public static string Size(long n)=>n>=1073741824?$"{n/1073741824d:F2} GB":n>=1048576?$"{n/1048576d:F1} MB":$"{n/1024d:F1} KB";
 public static string Key(Release l,Asset a)=>$"{l.id}/{a.id}/{a.size}/{a.updated_at}/{a.digest}";
 public static string[] Words(string s)=>(s??throw new Exception("配置字段不能为空")).Split(new[]{',','，',';','；','\n'},StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
 public static List<Pick> Match(Repo r,Release rel){
 var all=new List<(Pick p,int score,string group)>();
 foreach(var a in rel.assets){
 string n=a.name.ToLowerInvariant(),e=Path.GetExtension(n),p=e==".apk"?"Android":"Windows";
 if(!new[]{".apk",".exe",".msi",".msix",".msixbundle",".appx",".zip",".7z"}.Contains(e))continue;
 bool apk=p=="Android";int arch=apk?r.Android:r.Windows;
 if(r.Manual.Length>0){
 if(Words(r.Manual).Contains(a.name))all.Add((new(p,a),1,a.name));continue;}
 bool Has(string pattern)=>Regex.IsMatch(n,pattern);
 if(arch==0||!Words(r.Include).All(x=>n.Contains(x,StringComparison.OrdinalIgnoreCase))||
 Words(r.Exclude).Any(x=>n.Contains(x,StringComparison.OrdinalIgnoreCase))||
 (r.Ext.Length>0&&!Words(r.Ext).Any(x=>x.TrimStart('.').Equals(e.TrimStart('.'),StringComparison.OrdinalIgnoreCase)))||
 (r.Pattern!=""&&!Regex.IsMatch(a.name,r.Pattern,RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(200))))continue;
 bool custom=r.Pattern!=""||r.Include!=""||r.Ext!="";
 if(!custom&&Has(@"linux|darwin|macos|osx|android.*\.zip|(^|[-_.])ios\b|debug|symbols?|source|delta|patch|blockmap|uninstall|\.pdb|sdk[-_.]|update[-_.]|installer-web"))continue;
 bool portable=!apk&&(e==".zip"||e==".7z"||Has("portable|noinstall"));
 if(!apk&&r.Kind!=2&&portable!=(r.Kind==1))continue;
 if(!custom&&portable&&Has(@"android|mac[-_.]|freebsd|ubuntu|debian|symbols|musl|gnu[-_.]"))continue;
 bool universal=Has("universal|all-abi|anycpu|noarch");
 int cpu=universal?0:Has("arm[-_]?64|aarch64|armv8")?2:Has("armeabi|arm32|armv7")?4:Has("x86[-_]?64|amd64|x64|win64|(?:^|[-_.])64bit")?1:Has("x86|i[3-6]86|win32|32bit")?3:0;
 int wanted=apk?new[]{0,2,0,4,1,3}[arch]:arch;
 if(!custom&&cpu!=0&&wanted!=cpu)continue;
 if(!custom&&cpu==0&&Has(@"riscv|loongarch|mips|ppc64|armhf|ia64"))continue;
 int score=(Has(@"(?:^|[-_.])cli[-_.]")?-25:0)+(cpu==wanted&&cpu!=0?100:universal?65:cpu==0?40:0)+(Has("windows|win[-_.]|win64")?10:0)+(Has("setup|install")?5:0)+(e==".exe"?3:e==".msi"?2:0);
 all.Add((new(p,a),score,p+portable));
 }
 return all.GroupBy(x=>x.group).Select(g=>g.MaxBy(x=>x.score).p).ToList();
 }
}
partial class Store:IDisposable {
 SqliteConnection db;
 public Store(){
 Directory.CreateDirectory(Data);
 db=new(new SqliteConnectionStringBuilder{DataSource=Path.Combine(Data,"desk.db"),Pooling=false}.ToString());db.Open();
 using var c=db.CreateCommand();c.CommandText="create table if not exists kv(k text primary key,v text)";c.ExecuteNonQuery();
 }
 public T Read<T>(string k,T fallback){
 using var c=db.CreateCommand();c.CommandText="select v from kv where k=$k";c.Parameters.AddWithValue("$k",k);
 return c.ExecuteScalar() is string v?JsonSerializer.Deserialize<T>(v):fallback;
 }
 public void Save(string k,object o){
 using var c=db.CreateCommand();c.CommandText="insert or replace into kv values($k,$v)";c.Parameters.AddWithValue("$k",k);c.Parameters.AddWithValue("$v",Serialize(o));c.ExecuteNonQuery();
 }
 public void CommitMove(Config cfg,List<Entry> files){using var cmd=db.CreateCommand();cmd.CommandText="insert or replace into kv values ('config',$c),('files',$f)";cmd.Parameters.AddWithValue("$c",Serialize(cfg));cmd.Parameters.AddWithValue("$f",Serialize(files));cmd.ExecuteNonQuery();} public void Dispose()=>db.Dispose();
}
class Job {
 public Repo R; public Release L; public Pick P;
 public string EngineName=""; public string Status="等待中"; public double Progress; public bool Pause,Done;
 public CancellationTokenSource Stop=new();
}
partial class Engine {
 public Store Db=new();
 public Config C;
 public List<Entry> Files;
 public List<Log> Logs;
 public List<Job> Jobs=new();
 public Dictionary<string,Release> Releases=new();
 public Dictionary<string,string> State=new();
 public Action Refresh=()=>{};
 public bool Busy;
 public Engine(){InitApi();C=Db.Read("config",new Config{Layout=3});State=Db.Read("state",new Dictionary<string,string>());Files=Db.Read("files",new List<Entry>());Logs=Db.Read("logs",new List<Log>());AdaptOnMove();}
 public string Token {
 get=>TokenUnavailable?"":UnprotectToken(Db.Read("token",""));
 set{Db.Save("token",ProtectToken(value));InitApi();}
 }
 public void Log(string name,string msg,string url=""){
 Logs.Insert(0,new(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),name,msg,url));if(Logs.Count>1500)Logs.RemoveAt(Logs.Count-1);Db.Save("logs",Logs);
 }
 public HttpClient Client(Config cfg=null){
 cfg??=C;var h=new HttpClientHandler();
 if(cfg.Proxy=="direct")h.UseProxy=false;else if(cfg.Proxy!="")h.Proxy=new WebProxy(new Uri(cfg.Proxy));
 var c=new HttpClient(h){Timeout=TimeSpan.FromSeconds(cfg.Timeout)};c.DefaultRequestHeaders.UserAgent.ParseAdd("ReleaseDesk/"+Official.Label);return c;
 }
 public string Target(Repo r,Release l,Pick p){
 string dir=C.PackageDir(r,l.tag_name,p.Platform);


 string n=Safe(p.File.name);
 if(C.Rename){
 var a=Regex.Match(n,@"arm[-_]?64|aarch64|armeabi-v7a|x86[-_]?64|x64|amd64|x86|universal",RegexOptions.IgnoreCase);
 n=Safe($"{r.Name}_{l.tag_name}_{p.Platform}"+(a.Success?"_"+a.Value:"")+(Regex.IsMatch(n,"portable",RegexOptions.IgnoreCase)?"_portable":"")+Path.GetExtension(n));}
 return Path.Combine(dir,n);
 }
 static async Task<string> Hash(string path,CancellationToken ct=default){
 using var f=File.OpenRead(path);return Convert.ToHexString(await SHA256.HashDataAsync(f,ct));}
 public async Task Run(IEnumerable<Repo> list,bool download,bool force=false,Release manual=null,bool fresh=false){
 if(Busy)throw new Exception("当前有任务正在运行");Busy=true;
 try{
 Jobs.RemoveAll(j=>j.Done);
 var queue=new List<Job>();
 foreach(var r in list.ToArray()){
 try{
 State[r.Id]="检查中…";Refresh();if(r.Custom!="")Directory.CreateDirectory(C.Location(r));
 Release l=manual;
 for(int i=0;l==null;i++){try{l=await Fetch(r,fresh:fresh);}catch(Exception failure)when(i<C.Retry&&!Paused&&failure is HttpRequestException or TaskCanceledException){await Task.Delay(1200);}}
 Releases[r.Id]=l;
 var picks=Match(r,l);
 int count=0;
 foreach(var p in picks)if(force||!await Current(r,l,p)){count++;if(download)queue.Add(new(){R=r,L=l,P=p});}
 State[r.Id]=picks.Count==0?"未匹配安装包":count==0?"已是最新":download?"等待下载":"有更新";
 Log(r.Name,l.tag_name+(manual==null&&Cached.Contains(r.Id)?" · 10 分钟缓存":"")+" · "+State[r.Id]+(picks.Count==0?"，请检查平台、规则或手动选择":""),l.html_url);
 }catch(Exception ex){State[r.Id]=Failure(ex);Log(r.Name,Failure(ex)+" · "+ex.Message);}
 }
 Jobs.AddRange(queue);Refresh();
 using var gate=new SemaphoreSlim(C.Parallel);
 await Task.WhenAll(queue.Select(async j=>{
 await gate.WaitAsync();
 try{
 for(int i=0;;i++){
 try{await Transfer(j);j.Status="下载成功";break;}
 catch(Exception)when(i<C.Retry&&!j.Stop.IsCancellationRequested){j.Status=$"重试 {i+1}/{C.Retry}";await Task.Delay(1500,j.Stop.Token);}
 }
 }catch(Exception e){j.Status=j.Stop.IsCancellationRequested?"已取消":"失败 · "+e.Message;}
 finally{gate.Release();j.Done=true;Log(j.R.Name,$"{j.L.tag_name} · {j.EngineName} · {j.P.File.name} · {j.Status}",j.L.html_url);Refresh();}
 }));
 foreach(var g in queue.GroupBy(j=>j.R.Id)){
 bool ok=g.All(j=>j.Status=="下载成功");State[g.Key]=ok?"下载成功":"未全部完成";
 if(ok&&manual==null)await Clean(g.First().R,g.First().L.tag_name,g.Select(j=>j.P.Platform).Distinct());
 }
 }finally{try{await CloseAria();}finally{Busy=false;Db.Save("state",State);Refresh();}}
 }
 internal async Task Clean(Repo source,string currentTag,IEnumerable<string> platforms){
 if(C.Keep==0)return; string repo=source.Id;
 foreach(var p in platforms){
 var list=Files.Where(f=>f.Repo==repo&&f.Platform==p&&C.Owns(source,f)).Reverse().ToList();
 var old=list.Select(x=>x.Tag).Prepend(currentTag).Distinct().Skip(C.Keep).ToHashSet();
 foreach(var x in list.Where(x=>old.Contains(x.Tag))){
 try{
 if(x.External||Files.Any(y=>y!=x&&Paths.Equals(y.Path,x.Path)))continue; if(File.Exists(x.Path)){
 if(await Hash(x.Path)!=x.Hash)continue;
 File.Delete(x.Path);}
 Files.Remove(x);
 }catch(Exception e){Log(repo,"清理失败 · "+e.Message);}
 }}
 Db.Save("files",Files);
 }
 public async Task StreamFile(Asset a,string tmp,Job j,bool loopbackTest=false){
 var ct=j.Stop.Token;
 if(!Uri.TryCreate(a.browser_download_url,UriKind.Absolute,out var u)||!(u.Scheme=="https"&&u.Host=="github.com"||loopbackTest&&u.IsLoopback&&u.Scheme=="http"))throw new Exception("资源地址无效");
 using var client=Client();
 long pos=File.Exists(tmp)?new FileInfo(tmp).Length:0;
 if(pos>=a.size)pos=0;
 using var req=new HttpRequestMessage(HttpMethod.Get,u);
 if(pos>0)req.Headers.Range=new(pos,null);
 using var resp=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct);
 resp.EnsureSuccessStatusCode();
 if(resp.StatusCode!=HttpStatusCode.PartialContent)pos=0;
 else if(resp.Content.Headers.ContentRange?.From!=pos)throw new Exception("续传位置不符");
 using var input=await resp.Content.ReadAsStreamAsync(ct);
 using(var output=new FileStream(tmp,pos==0?FileMode.Create:FileMode.Append,FileAccess.Write,FileShare.None,65536,true)){
 byte[] buf=new byte[65536];var watch=Stopwatch.StartNew();long start=pos;
 while(true){
 while(j.Pause){j.Status="已暂停";await Task.Delay(200,ct);}
 using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(C.Timeout));
 int read=await input.ReadAsync(buf,timeout.Token);if(read==0)break;
 pos+=read;if(pos>a.size)throw new Exception("资源大小异常");
 await output.WriteAsync(buf.AsMemory(0,read),ct);await Throttle(read,ct);
 double sec=Math.Max(.01,watch.Elapsed.TotalSeconds);
 j.Progress=100d*pos/Math.Max(1,a.size);j.Status=$"HttpClient · {Size(pos)} / {Size(a.size)}    {Size((long)((pos-start)/sec))}/s";
 if(C.Limit>0){double delay=(pos-start)/(1024d*C.Limit)-sec;if(delay>0)await Task.Delay(TimeSpan.FromSeconds(delay),ct);}
 }}
 if(pos!=a.size)throw new Exception("下载不完整");
 if(a.digest?.StartsWith("sha256:",StringComparison.OrdinalIgnoreCase)==true&&!a.digest[7..].Equals(await Hash(tmp,ct),StringComparison.OrdinalIgnoreCase)){File.Delete(tmp);throw new Exception("SHA-256 校验失败");}
 }
 async Task Transfer(Job j){
 var a=j.P.File;var r=j.R;var l=j.L;var ct=j.Stop.Token;
 string path=Target(r,l,j.P),dir=Path.GetDirectoryName(path);
 Directory.CreateDirectory(dir);
 string tmp=Path.Combine(dir,".rd-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Key(l,a))))[..24]+".part");
 j.Status="连接中…";await DownloadPackage(a,tmp,j);
 var hash=await Hash(tmp,ct);ct.ThrowIfCancellationRequested();
 if(await Current(r,l,j.P,hash,ct)){File.Delete(tmp);return;} string dest=path;
 ct.ThrowIfCancellationRequested();
 for(int i=1;File.Exists(dest);i++){
 var prev=Files.FindLast(x=>x.Path==dest&&x.Repo==r.Id&&x.Key==Key(l,a));
 if(prev!=null&&prev.Hash==hash&&await Hash(dest,ct)==hash){File.Delete(tmp);return;}
 dest=Path.Combine(dir,Path.GetFileNameWithoutExtension(path)+$" ({i})"+Path.GetExtension(path));}
 File.Move(tmp,dest);Files.RemoveAll(x=>x.Path==dest);
 Files.Add(new(r.Id,j.P.Platform,l.tag_name,Key(l,a),dest,hash));Db.Save("files",Files);
 }
}
