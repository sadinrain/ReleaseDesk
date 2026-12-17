using System.Net.Sockets;

sealed class AriaSession: IAsyncDisposable {
 readonly Config config;
 readonly Process process=new();
 readonly HttpClient rpc=new(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromSeconds(5)};
 readonly string secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
 bool started;
 public string Version {get;private set;}
 public AriaSession(Config c){config=c;}

 async Task<JsonElement> Call(string method,params object[] args){
 var payload=JsonSerializer.Serialize(new{jsonrpc="2.0",id=Guid.NewGuid().ToString("N"),method="aria2."+method,
 @params=new object[]{"token:"+secret}.Concat(args).ToArray()});
 using var data=new StringContent(payload,Encoding.UTF8,"application/json");
 using var res=await rpc.PostAsync("jsonrpc",data);
 using var doc=JsonDocument.Parse(await res.Content.ReadAsStringAsync());
 if(!doc.RootElement.TryGetProperty("result",out var result))
 throw new IOException("aria2 RPC 操作失败 · "+method);
 return result.Clone();
 }
 public async Task Start(string exe,string hash){
 using var locked=File.OpenRead(exe);
 if(!Convert.ToHexString(await SHA256.HashDataAsync(locked)).Equals(hash,StringComparison.OrdinalIgnoreCase))
 throw new InvalidDataException("aria2 完整性校验失败，请恢复默认引擎或重新选择外部引擎");
 int port;
 using(var listener=new TcpListener(IPAddress.Loopback,0)){
 listener.Start();port=((IPEndPoint)listener.LocalEndpoint).Port;
 }
 rpc.BaseAddress=new Uri($"http://127.0.0.1:{port}/");
 var cfg=Path.Combine(Path.GetTempPath(),"rd-"+Guid.NewGuid().ToString("N")+".conf");
 try{
 await File.WriteAllTextAsync(cfg,"rpc-secret="+secret+"\n",new UTF8Encoding(false));
 var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)};
 foreach(string name in new[]{"http_proxy","https_proxy","all_proxy","no_proxy","ftp_proxy"})psi.Environment.Remove(name);
 foreach(var arg in new[]{"--conf-path="+cfg,"--enable-rpc=true","--rpc-listen-all=false","--rpc-allow-origin-all=false",
 "--rpc-listen-port="+port,"--stop-with-process="+Environment.ProcessId,"--enable-dht=false","--enable-dht6=false",
 "--follow-torrent=false","--follow-metalink=false","--no-netrc=true","--disable-ipv6=true","--file-allocation=none",
 "--auto-file-renaming=false","--auto-save-interval=1","--save-session-interval=0","--max-tries=1","--check-certificate=true",
 "--max-concurrent-downloads="+config.Parallel,"--max-overall-download-limit="+config.GlobalLimit+"K","--quiet=true"})psi.ArgumentList.Add(arg);
 process.StartInfo=psi;started=process.Start();
 for(int i=0;i<60;i++){
 if(!started||process.HasExited)throw new IOException("aria2 启动失败，请检查引擎版本和本机端口");
 try{Version=(await Call("getVersion")).GetProperty("version").GetString();return;}
 catch(HttpRequestException){await Task.Delay(100);}
 }
 throw new TimeoutException("aria2 启动超时");
 }finally{File.Delete(cfg);}
 }
 public async Task Rate(int kb){
 await Call("changeGlobalOption",new Dictionary<string,string>{{"max-overall-download-limit",kb+"K"}});
 }
 public static string Proxy(Config c,Uri url){
 if(c.Proxy=="direct")return "";
 Uri proxy=null;
 if(c.Proxy==""){
 var system=HttpClient.DefaultProxy;
 if(!system.IsBypassed(url))proxy=system.GetProxy(url);
 }else proxy=new Uri(c.Proxy);
 if(proxy==null||proxy==url)return "";
 if(proxy.Scheme!="http"||proxy.UserInfo!="")throw new NotSupportedException("此代理类型需要 HttpClient，已禁止 aria2 绕过代理");
 return proxy.AbsoluteUri;
 }
 public async Task Download(Asset file,string tmp,Job job,string proxy){
 var ct=job.Stop.Token;
 ct.ThrowIfCancellationRequested();
 var controls=tmp+".aria2";
 if(!config.Resume){File.Delete(tmp);File.Delete(controls);}
 if(File.Exists(tmp)&&!File.Exists(controls))File.Delete(tmp);
 if(!File.Exists(tmp)&&File.Exists(controls))File.Delete(controls);
 var opts=new Dictionary<string,string>{
 ["dir"]=Path.GetDirectoryName(tmp),["out"]=Path.GetFileName(tmp),
 ["max-connection-per-server"]=config.Connections.ToString(),["split"]=config.Splits.ToString(),
 ["min-split-size"]=config.MinSplit+"M",["max-download-limit"]=config.Limit+"K",
 ["timeout"]=config.Timeout.ToString(),["connect-timeout"]=config.Timeout.ToString(),
 ["continue"]=config.Resume?"true":"false",["allow-overwrite"]="false",["user-agent"]="ReleaseDesk/"+Official.Label,
 ["auto-file-renaming"]="false",["file-allocation"]="none"
 };
 if(proxy!="")opts["all-proxy"]=proxy;
 if(config.AriaCheck&&file.digest?.StartsWith("sha256:",StringComparison.OrdinalIgnoreCase)==true)
 opts["checksum"]="sha-256="+file.digest.Substring(7);
 var gid=(await Call("addUri",new[]{file.browser_download_url},opts)).GetString();
 bool paused=false,done=false;
 try{
 while(true){
 await Task.Delay(250,ct);
 var st=await Call("tellStatus",gid,new[]{"status","totalLength","completedLength","downloadSpeed","errorCode"});
 var status=st.GetProperty("status").GetString();
 long Number(string name)=>long.Parse(st.GetProperty(name).GetString());
 long total=Number("totalLength"),pos=Number("completedLength");
 if(total>0&&total!=file.size)throw new InvalidDataException("aria2 文件大小与发布信息不符");
 if(status=="complete"){done=true;job.Progress=100;return;}
 if(status is "removed" or "error")throw new IOException("aria2 下载失败，错误码 "+(st.TryGetProperty("errorCode",out var err)?err.GetString():"未知"));
 bool hold=job.Halted;
 if(hold!=paused){await Call(hold?"pause":"unpause",gid);paused=hold;}
 job.Speed=paused?0:Number("downloadSpeed");job.SampleTime=Environment.TickCount64;
 job.Progress=100d*pos/Math.Max(file.size,1);
 job.Status=paused?"aria2 · 已暂停":$"aria2 · {Size(pos)} / {Size(file.size)}    {Size(Number("downloadSpeed"))}/s";
 }
 }finally{
 if(!done)try{await Call("forceRemove",gid);}catch{}
 try{await Call("removeDownloadResult",gid);}catch{}
 }
 }
 public async ValueTask DisposeAsync(){
 try{
 if(started&&!process.HasExited){
 try{await Call("forceShutdown");}catch{}
 if(!await Task.Run(()=>process.WaitForExit(2800)))process.Kill();
 }
 }catch(InvalidOperationException){}
 finally{process.Dispose();rpc.Dispose();}
 }
}
