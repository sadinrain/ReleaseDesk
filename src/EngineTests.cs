using System.Net.Sockets;
using System.Collections.Concurrent;
sealed class RangeFixture:IDisposable {
 readonly TcpListener listener=new(IPAddress.Loopback,0);
 readonly CancellationTokenSource stop=new();
 public readonly byte[] Data=new byte[12*1024*1024];
 public readonly ConcurrentQueue<int> Starts=new();
 public string Url=>"http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/test.apk";
 public RangeFixture(){
 new Random(820).NextBytes(Data);listener.Start();
 _=Task.Run(async()=>{
 try{while(!stop.IsCancellationRequested){
 var socket=await listener.AcceptTcpClientAsync(stop.Token);
 _=Send(socket,stop.Token);
 }}catch(Exception)when(stop.IsCancellationRequested){}
 });
 }
 async Task Send(TcpClient client,CancellationToken token){
 try{
 using var socket=client;
 using var io=client.GetStream();using var reader=new StreamReader(io,Encoding.ASCII);
 int start=0,end=Data.Length-1;bool range=false;
 var first=await reader.ReadLineAsync(token);
 while(await reader.ReadLineAsync(token) is {Length:>0} line){
 var m=Regex.Match(line,@"^Range:\s*bytes=(\d+)-(\d*)",RegexOptions.IgnoreCase);
 if(m.Success){range=true;start=int.Parse(m.Groups[1].Value);if(m.Groups[2].Length>0)end=Math.Min(end,int.Parse(m.Groups[2].Value));}
 }
 Starts.Enqueue(start);
 string header=range?$"206 Partial Content\r\nContent-Range: bytes {start}-{end}/{Data.Length}":"200 OK";
 await io.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {header}\r\nAccept-Ranges: bytes\r\nContent-Length: {end-start+1}\r\nContent-Type: application/octet-stream\r\nConnection: close\r\n\r\n"),token);
 if(first?.StartsWith("HEAD ")==true)return;
 for(int n=start;n<=end;n+=32768){
 await io.WriteAsync(Data.AsMemory(n,Math.Min(32768,end-n+1)),token);
 await Task.Delay(6,token);
 }
 }catch(Exception e)when(e is IOException or SocketException or OperationCanceledException or ObjectDisposedException){}
 }
 public void Dispose(){stop.Cancel();listener.Stop();}
}
partial class Desk {
 public async Task TestEngines(){
 var report=Path.Combine(AppContext.BaseDirectory,"engine-tests.txt");
 File.WriteAllText(report,"");
 void Assert(bool b,string s){if(!b)throw new Exception(s);File.AppendAllText(report,s+"\n");}
 Directory.CreateDirectory(Path.GetDirectoryName(Engine.Builtin));
 File.Copy(Path.Combine(AppContext.BaseDirectory,"Engines","aria2","aria2c.exe"),Engine.Builtin);
 using var server=new RangeFixture();
 var hash=Convert.ToHexString(SHA256.HashData(server.Data));
 var asset=new Asset(12,"demo.apk",server.Data.Length,"today","sha256:"+hash,server.Url);
 string target=Path.Combine(Home,"sample.part");
 var legacy=JsonSerializer.Deserialize<Config>("""{"Parallel":3,"Limit":0}""");
 Assert(legacy.UseAria&&legacy.AutoFallback&&legacy.Connections==8&&legacy.Splits==8,"Legacy defaults");
 C.Proxy="direct";C.MinSplit=1;C.AutoFallback=false;C.GlobalLimit=2048;
 try{
 Assert(await E.InspectEngine(E.Choice,true)==Engine.AriaVersion,"Verified official engine via RPC");
 var job=new Job();job.Stop.CancelAfter(25000);
 var pending=E.DownloadPackage(asset,target,job,true);
 for(int i=0;i<150&&!pending.IsCompleted&&job.Progress<5;i++)await Task.Delay(100);
 if(pending.IsCompleted)await pending;
 Assert(job.Progress>0&&job.Progress<100&&server.Starts.Any(n=>n>0),"Ranges "+string.Join(',',server.Starts));
 job.Pause=true;
 for(int i=0;i<50&&!pending.IsCompleted&&!job.Status.Contains("已暂停");i++)await Task.Delay(100);
 if(pending.IsCompleted)await pending;
 Assert(job.Status.Contains("已暂停"),"Paused");
 job.Pause=false;
 for(int i=0;i<70&&!pending.IsCompleted&&job.Progress<36;i++)await Task.Delay(100);
 Assert(job.Progress>=36&&!pending.IsCompleted,"Continued to "+job.Progress+" percent");job.Stop.Cancel();
 try{await pending;throw new Exception("Cancel not observed");}catch(OperationCanceledException){}
 await E.CloseAria();
 Assert(File.Exists(target+".a2.aria2"),"Saved segmented control file");
 server.Starts.Clear();C.GlobalLimit=2048;
 var resumed=new Job();resumed.Stop.CancelAfter(25000);
 var continuation=E.DownloadPackage(asset,target,resumed,true);
 for(int i=0;i<100&&!continuation.IsCompleted&&resumed.Progress==0;i++)await Task.Delay(50);
 var carried=resumed.Progress;
 await continuation;
 Assert(resumed.EngineName=="aria2"&&server.Starts.Count>0&&carried>=20,"First resumed progress "+carried+" percent, ranges "+string.Join(',',server.Starts));
 Assert(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target)))==hash,"Verified resumed content");
 await E.CloseAria();
 C.GlobalLimit=0;var ext=Path.Combine(Home,"aria2c.exe");File.Copy(Engine.Builtin,ext);await E.SelectExternal(ext);
 Assert(E.Choice.File==ext,"External engine selected");
 File.AppendAllText(ext,"broken");C.AutoFallback=true;
 var fallback=new Job();await E.DownloadPackage(asset,target+".fallback",fallback,true);
 Assert(fallback.EngineName=="HttpClient"&&Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target+".fallback")))==hash,"Changed EXE blocked, HttpClient succeeded");
 await E.CloseAria();await E.InstallEngine();
 Assert(E.Choice.File==Engine.Builtin,"Restored built-in engine");
 C.Proxy="socks5://127.0.0.1:1";
 try{AriaSession.Proxy(C,new Uri("https://github.com"));throw new Exception("proxy bypass");}catch(NotSupportedException){}
 C.Proxy="direct";C.UseAria=false;
 var http=new Job();await E.DownloadPackage(asset,target+".http",http,true);
 Assert(http.EngineName=="HttpClient","HttpClient mode and SOCKS proxy guard");
 if(Environment.GetCommandLineArgs().Contains("--live-github")){
 C.UseAria=true;C.AutoFallback=false;C.Proxy="";
 var live=new Job();live.Stop.CancelAfter(90000);
 var remote=new Asset(13,"aria2-1.37.0-win-64bit-build1.zip",2475379,"today","sha256:67d015301eef0b612191212d564c5bb0a14b5b9c4796b76454276a4d28d9b288","https://github.com/aria2/aria2/releases/download/release-1.37.0/aria2-1.37.0-win-64bit-build1.zip");
 await E.DownloadPackage(remote,target+".live",live);
 Assert(live.EngineName=="aria2","Live GitHub HTTPS and SHA-256");
 }
 Page(3);UpdateLayout();
 }finally{await E.CloseAria();}
 }
}
