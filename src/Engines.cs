using System.IO.Compression;

partial class Config {
 public bool UseAria {get;set;}=true;
 public bool AutoFallback {get;set;}=true;
 public bool Resume {get;set;}=true;
 public bool AriaCheck {get;set;}=true;
 public int Connections {get;set;}=8;
 public int Splits {get;set;}=8;
 public int MinSplit {get;set;}=4;
 public int GlobalLimit {get;set;}
}
record EngineChoice(string File,string Hash,string Version);
partial class Engine {
 public const string AriaVersion="1.37.0";
 public const string AriaHash="BE2099C214F63A3CB4954B09A0BECD6E2E34660B886D4C898D260FEBFE9D70C2";
 const string ZipHash="67D015301EEF0B612191212D564C5BB0A14B5B9C4796B76454276A4D28D9B288";
 public static string Builtin=>Path.Combine(Home,"Engines","aria2","aria2c.exe");
 public EngineChoice Choice=>Db.Read<EngineChoice>("ariaChoice",null)??new(Builtin,AriaHash,AriaVersion);
 public async Task<string> InspectEngine(EngineChoice choice,bool launch){
 if(!Regular(choice.File))throw new FileNotFoundException("未找到 aria2c.exe，请恢复默认引擎");
 if(!Paths.Equals(await Hash(choice.File),choice.Hash))throw new InvalidDataException("引擎 SHA-256 不匹配，已阻止启动");
 if(!launch)return choice.Version;
 await using var session=new AriaSession(C);
 await session.Start(choice.File,choice.Hash);
 return session.Version;
 }
 public async Task SelectExternal(string file){
 var candidate=new EngineChoice(file,await Hash(file),"");
 var version=await InspectEngine(candidate,true);
 Db.Save("ariaChoice",candidate with {Version=version});
 }
 public async Task InstallEngine(Asset asset=null,string version=AriaVersion){
 bool bundled=asset==null;
 var uri=bundled?"https://github.com/aria2/aria2/releases/download/release-1.37.0/aria2-1.37.0-win-64bit-build1.zip":asset.browser_download_url;
 if(!uri.StartsWith("https://github.com/aria2/aria2/releases/download/",StringComparison.OrdinalIgnoreCase)||
 !Regex.IsMatch(version,@"^\d+\.\d+\.\d+$")||(!bundled&&asset.digest?.StartsWith("sha256:")!=true))
 throw new InvalidDataException("缺少可信来源或 SHA-256，已停止安装");
 var expected=bundled?ZipHash:asset.digest[7..];
 var dest=bundled?Builtin:Path.Combine(Data,"Engines",version,"aria2c.exe");
 if(bundled&&Regular(dest)&&Paths.Equals(await Hash(dest),AriaHash)){Db.ResetChoice();return;}
 using var client=Client();client.MaxResponseContentBufferSize=32*1024*1024;
 var bytes=await client.GetByteArrayAsync(uri);
 if(!Paths.Equals(Convert.ToHexString(SHA256.HashData(bytes)),expected))throw new InvalidDataException("官方引擎压缩包校验失败");
 using var zip=new ZipArchive(new MemoryStream(bytes));
 var dir=Path.GetDirectoryName(dest);Directory.CreateDirectory(dir);
 var binary=zip.Entries.Single(x=>x.Name=="aria2c.exe");
 if(binary.Length>64*1024*1024)throw new InvalidDataException("引擎文件大小异常");
 var tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
 try{
 binary.ExtractToFile(tmp);
 var hash=await Hash(tmp);
 if(bundled&&hash!=AriaHash)throw new InvalidDataException("内置引擎校验失败");
 foreach(var item in zip.Entries.Where(x=>x.Name is "AUTHORS" or "COPYING" or "LICENSE.OpenSSL" or "README.mingw" or "NEWS"))
 if(!File.Exists(Path.Combine(dir,item.Name)))item.ExtractToFile(Path.Combine(dir,item.Name));
 File.Move(tmp,dest,true);
 if(bundled)Db.ResetChoice();
 else Db.Save("ariaChoice",new EngineChoice(dest,hash,version));
 }finally{File.Delete(tmp);}
 }
 async Task<AriaSession> OpenAria(){
 var choice=Choice;
 if(Paths.Equals(choice.File,Builtin)&&!File.Exists(Builtin)){
 await InstallEngine();choice=Choice;
 }
 var session=new AriaSession(C);
 try{
 await session.Start(choice.File,choice.Hash);
 return session;
 }catch{await session.DisposeAsync();throw;}
 }
 Task<AriaSession> activeSession;
 int httpJobs;
 readonly SemaphoreSlim rateGate=new(1,1);
 long nextByteTime;
 async Task Balance(){
 if(C.GlobalLimit<=0||activeSession?.IsCompletedSuccessfully!=true)return;
 await rateGate.WaitAsync();
 try{
 var session=await activeSession;
 await session.Rate(httpJobs==0?C.GlobalLimit:Math.Max(1,C.GlobalLimit/2));
 }catch{}finally{rateGate.Release();}
 }
 async Task Throttle(int bytes,CancellationToken ct){
 if(C.GlobalLimit==0)return;
 long rate=1024L*C.GlobalLimit;
 if(activeSession?.IsCompletedSuccessfully==true&&C.UseAria)rate/=2;
 var now=Environment.TickCount64;
 nextByteTime=Math.Max(now,nextByteTime)+(long)Math.Ceiling(bytes*1000d/rate);
 await Task.Delay(TimeSpan.FromMilliseconds(nextByteTime-now),ct);
 }
 internal async Task DownloadPackage(Asset asset,string path,Job job,bool loopbackTest=false){
 if(!Uri.TryCreate(asset.browser_download_url,UriKind.Absolute,out var url)||
 !(url.Scheme=="https"&&url.Host=="github.com"||loopbackTest&&url.IsLoopback&&url.Scheme=="http"))
 throw new Exception("资源地址无效");
 var ct=job.Stop.Token;ct.ThrowIfCancellationRequested();
 var multi=path+".a2";
 if(C.UseAria){
 try{
 var proxy=AriaSession.Proxy(C,url);
 activeSession??=OpenAria();
 var session=await activeSession;
 if(httpJobs>0)await Balance();
 job.EngineName="aria2";
 await session.Download(asset,multi,job,proxy);
 ct.ThrowIfCancellationRequested();
 if(!File.Exists(multi)||new FileInfo(multi).Length!=asset.size)throw new IOException("aria2 文件不完整");
 if(asset.digest?.StartsWith("sha256:",StringComparison.OrdinalIgnoreCase)==true&&!Paths.Equals(await Hash(multi,ct),asset.digest[7..])){
 File.Delete(multi);throw new InvalidDataException("aria2 SHA-256 校验失败");
 }
 File.Move(multi,path,true);File.Delete(multi+".aria2");
 return;
 }catch(Exception ex)when(!ct.IsCancellationRequested&&C.AutoFallback){
 Log(job.R?.Name??"下载引擎","aria2 切换至 HttpClient · "+ex.Message);
 job.Status="切换至 HttpClient…";job.Progress=0;
 }
 }
 ct.ThrowIfCancellationRequested();
 job.EngineName="HttpClient";
 httpJobs++;
 try{
 await Balance();
 if(!C.Resume)File.Delete(path);
 await StreamFile(asset,path,job,loopbackTest);
 if(C.UseAria){File.Delete(multi+".aria2");File.Delete(multi);}
 }finally{httpJobs--;await Balance();}
 }
 internal async Task CloseAria(){
 var session=activeSession;activeSession=null;nextByteTime=0;
 if(session?.IsCompletedSuccessfully==true)await session.Result.DisposeAsync();
 }
}
partial class Store{
 public void ResetChoice(){
 using var cmd=db.CreateCommand();cmd.CommandText="delete from kv where k='ariaChoice'";cmd.ExecuteNonQuery();
 }
}
