using System.IO.Compression;
record Bundle(int Format,DateTimeOffset Created,DevicePaths Origin,Config Settings,List<Entry> Files,
 List<Log> Logs,Dictionary<string,string> State,Dictionary<int,long> Payload,bool TokenIncluded);
record RestorePlan(Bundle Source,Config Target,byte[] Manifest,string Archive);
partial class Engine {
 public string BackupDir=>Path.Combine(Home,"Backup");
 static byte[] KeyFor(string password,byte[] salt)=>Rfc2898DeriveBytes.Pbkdf2(password,salt,600000,HashAlgorithmName.SHA256,32);
 static byte[] Seal(string password,string token,byte[] manifest){
 if(password.Length<10||string.IsNullOrWhiteSpace(password))throw new ArgumentException("迁移密码至少需要 10 个字符");
 var salt=RandomNumberGenerator.GetBytes(16);var nonce=RandomNumberGenerator.GetBytes(12);
 var key=KeyFor(password,salt);var raw=Encoding.UTF8.GetBytes(token);
 try{
 var cipher=new byte[raw.Length];var tag=new byte[16];
 using var aes=new AesGcm(key,16);aes.Encrypt(nonce,raw,cipher,tag,manifest);
 return [..salt,..nonce,..tag,..cipher];
 }finally{CryptographicOperations.ZeroMemory(key);CryptographicOperations.ZeroMemory(raw);}
 }
 static string Unseal(string password,byte[] data,byte[] manifest){
 if(data.Length<=44||string.IsNullOrEmpty(password))throw new ArgumentException("需要正确的迁移密码");
 var key=KeyFor(password,data[..16]);var raw=new byte[data.Length-44];
 try{
 using var aes=new AesGcm(key,16);
 aes.Decrypt(data[16..28],data[44..],data[28..44],raw,manifest);
 return ProtectToken(Encoding.UTF8.GetString(raw));
 }catch(CryptographicException){throw new InvalidDataException("迁移密码错误、密文损坏或备份信息已被改动。");}
 finally{CryptographicOperations.ZeroMemory(key);CryptographicOperations.ZeroMemory(raw);}
 }
 static byte[] ReadPart(ZipArchive zip,string name,int cap){
 var item=zip.GetEntry(name)??throw new InvalidDataException("备份缺少 "+name);
 if(item.Length<1||item.Length>cap)throw new InvalidDataException("备份内容长度异常");
 byte[] result=new byte[(int)item.Length];using var input=item.Open();input.ReadExactly(result);
 if(input.ReadByte()!=-1)throw new InvalidDataException("压缩内容长度不符");return result;
 }
 static async Task CopyChecked(Stream from,Stream to,long size,string hash,CancellationToken ct){
 using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
 var buffer=new byte[131072];int n;
 while((n=await from.ReadAsync(buffer,ct))>0){
 if((size-=n)<0)throw new InvalidDataException("安装包超出预期长度");
 digest.AppendData(buffer,0,n);await to.WriteAsync(buffer.AsMemory(0,n),ct);
 }
 if(size!=0||!Paths.Equals(Convert.ToHexString(digest.GetHashAndReset()),hash))throw new InvalidDataException("安装包校验失败，已取消操作。");
 }
 static bool Installer(Entry f)=>f.Platform is "Android" or "Windows"&&Packages.Contains(Path.GetExtension(f.Path))&&Safe(Path.GetFileName(f.Path))==Path.GetFileName(f.Path)&&Regex.IsMatch(f.Hash,@"\A[0-9a-fA-F]{64}\z");
 public async Task<string> ExportBundle(string dest,bool includeFiles,string password,Action<string> report,CancellationToken ct){
 if(Busy)throw new Exception("请等待任务结束");Busy=true;
 var tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
 try{
 if(Path.GetExtension(dest).ToLowerInvariant()!=".zip"||File.Exists(dest))throw new IOException("请使用新的 ZIP 文件名，现有备份不会被覆盖。");
 if(password!=null&&!HasToken)throw new Exception("没有可导出的有效 Token");
 var snap=new Bundle(1,DateTimeOffset.Now,DevicePaths.Here(),Clone(C),Files.ToList(),Logs.ToList(),new(State),new(),password!=null);
 Directory.CreateDirectory(Path.GetDirectoryName(dest));
 int skipped=0;
 using(var zip=ZipFile.Open(tmp,ZipArchiveMode.Create)){
 if(includeFiles)for(int i=0;i<snap.Files.Count;i++){
 ct.ThrowIfCancellationRequested();
 var f=snap.Files[i];
 if(!Installer(f)||!C.Repos.Any(r=>C.Owns(r,f))||!Regular(f.Path)){skipped++;continue;}
 report("校验并打包   "+Path.GetFileName(f.Path));
 using var input=File.OpenRead(f.Path);
 if(!Paths.Equals(Convert.ToHexString(await SHA256.HashDataAsync(input,ct)),f.Hash)){skipped++;continue;}
 input.Position=0;
 using var output=zip.CreateEntry("packages/"+i,CompressionLevel.NoCompression).Open();
 await CopyChecked(input,output,input.Length,f.Hash,ct);
 snap.Payload[i]=input.Length;
 }
 var manifest=Encoding.UTF8.GetBytes(Serialize(snap));
 using(var meta=zip.CreateEntry("ReleaseDesk.json").Open())await meta.WriteAsync(manifest,ct);
 if(password!=null){
 report("正在加密 Token…");var token=Token;
 var bytes=await Task.Run(()=>Seal(password,token,manifest),ct);
 using var enc=zip.CreateEntry("token.aes",CompressionLevel.NoCompression).Open();
 await enc.WriteAsync(bytes,ct);
 }}
 ct.ThrowIfCancellationRequested();File.Move(tmp,dest);
 return $"已备份 {snap.Settings.Repos.Count} 个仓库、{snap.Files.Count} 条下载记录、{snap.Logs.Count} 条日志及 {snap.Payload.Count} 个安装包。"+(skipped>0?$"\n跳过 {skipped} 条缺失、内容已变更或不在当前目录的记录，保留其索引。":"")+"\n"+dest;
 }finally{Busy=false;if(File.Exists(tmp))File.Delete(tmp);}
 }
 public RestorePlan Inspect(string path){
 using var zip=ZipFile.OpenRead(path);
 var bytes=ReadPart(zip,"ReleaseDesk.json",64*1024*1024);
 var doc=JsonSerializer.Deserialize<Bundle>(bytes);
 if(doc?.Format!=1||doc.Origin==null||doc.Settings==null||doc.Files==null||doc.Logs==null||doc.State==null||doc.Payload==null||
 doc.Files.Any(f=>!Installer(f)||!Valid(f.Repo)||string.IsNullOrWhiteSpace(f.Tag))||
 doc.Payload.Any(x=>x.Key<0||x.Key>=doc.Files.Count||x.Value<1||zip.GetEntry("packages/"+x.Key)?.Length!=x.Value))
 throw new InvalidDataException("无效的 ReleaseDesk 迁移包");
 var target=Clone(doc.Settings);
 // Never import a software update trust anchor from a migration archive.
 target.UpdateRepo=C.UpdateRepo;target.PublicKey=C.PublicKey;
 target.AdaptPaths(doc.Origin,true);
 // Preserve absolute locations when restoring this installation's own settings.
 if(doc.Origin==DevicePaths.Here()){
 if(doc.Settings.Root==C.Root)target.Root=C.Root;
 foreach(var r in target.Repos){
 var current=C.Repos.Find(x=>x.Id==r.Id);
 if(current!=null&&doc.Settings.Repos.Find(x=>x.Id==r.Id).Custom==current.Custom)r.Custom=current.Custom;
 }}
 SystemTasks.Check(target);
 return new(doc,target,bytes,path);
 }
 static void NoLinks(string dir){
 for(var d=new DirectoryInfo(dir);d!=null;d=d.Parent)
 if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("为避免写入重定向目录，已停止恢复："+d.FullName);
 }
 public async Task<string> RestoreBundle(RestorePlan plan,string password,Action<string> report,CancellationToken ct){
 if(Busy)throw new Exception("请等待任务结束");
 Busy=true;var created=new List<(string path,string hash)>();bool committed=false;
 try{
 using var zip=ZipFile.OpenRead(plan.Archive);
 if(!ReadPart(zip,"ReleaseDesk.json",64*1024*1024).SequenceEqual(plan.Manifest))throw new InvalidDataException("文件已更改，请重新打开");
 var doc=plan.Source;var target=plan.Target;
 var data=new Dictionary<string,object>();
 if(doc.TokenIncluded){
 report("正在验证迁移密码…");var secret=ReadPart(zip,"token.aes",16384);
 data["token"]=await Task.Run(()=>Unseal(password,secret,plan.Manifest),ct);
 }
 var restored=new List<Entry>();int reused=0,missing=0;
 for(int i=0;i<doc.Files.Count;i++){
 ct.ThrowIfCancellationRequested();
 var f=doc.Files[i];var r=target.Repos.Find(x=>x.Id==f.Repo);
 var name=Path.GetFileName(f.Path);
 var dir=r==null?Path.Combine(Home,"Downloads","Archive",Safe(f.Repo)):target.PackageDir(r,f.Tag,f.Platform);
 var dest=Path.Combine(dir,name);report("正在核对   "+name);
 bool packaged=doc.Payload.TryGetValue(i,out long length);
 bool external=true;
 if(packaged)NoLinks(dir);
 if(Regular(dest)&&Paths.Equals(await Hash(dest,ct),f.Hash)){reused++;external=f.External||!Files.Any(x=>x.Repo==f.Repo&&Paths.Equals(x.Path,dest)&&x.Hash==f.Hash&&!x.External);}
 else if(packaged){
 Directory.CreateDirectory(dir);
 var same=await FindVerified(dest,length,f.Hash,ct);
 if(same!=null){dest=same;reused++;}
 else{
 for(int j=1;File.Exists(dest)||Directory.Exists(dest);j++)dest=Path.Combine(dir,Path.GetFileNameWithoutExtension(name)+$" ({j})"+Path.GetExtension(name));
 var part=Path.Combine(dir,".rd-"+Guid.NewGuid().ToString("N")+".part");
 try{
 using(var output=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true))
 using(var input=zip.GetEntry("packages/"+i).Open())await CopyChecked(input,output,length,f.Hash,ct);
 File.Move(part,dest);created.Add((dest,f.Hash));external=f.External;
 }finally{if(File.Exists(part))File.Delete(part);}
 }}
 else{
 var parts=f.Key.Split('/');
 var found=parts.Length>=3&&long.TryParse(parts[2],out long size)?await FindVerified(dest,size,f.Hash,ct):null;
 if(found!=null){dest=found;reused++;}else missing++;
 }
 restored.Add(f with {Path=dest,External=external});
 }
 ct.ThrowIfCancellationRequested();
 Directory.CreateDirectory(BackupDir);
 var safety=Path.Combine(BackupDir,$"before-restore-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.db");
 Db.SnapshotTo(safety);
 data["files"]=restored;data["config"]=target;data["logs"]=doc.Logs;data["state"]=doc.State;data["device"]=DevicePaths.Here();data["registered"]=false;
 Db.Batch(data);committed=true;
 C=target;Files=restored;Logs=doc.Logs;State=doc.State;Jobs.Clear();Completed.Clear();InitApi();
 return $"已恢复 {C.Repos.Count} 个仓库、{Files.Count} 条记录和 {Logs.Count} 条日志。\n新建 {created.Count} 个安装包，复用 {reused} 个，未找到 {missing} 个。"+(missing>0?"请在复制安装包后扫描本地文件。":"")+"\n恢复前数据库已备份到 "+safety;
 }finally{
 if(!committed)foreach(var item in created)try{if(Regular(item.path)&&Paths.Equals(await Hash(item.path),item.hash))File.Delete(item.path);}catch{}
 Busy=false;
 }}
}
