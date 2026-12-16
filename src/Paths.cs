using System.Runtime.InteropServices;

record DevicePaths(string App,string Downloads,string Profile,string Desktop,string Documents,string Machine){
 [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr user,out IntPtr path);
 static string KnownDownloads(){
 var id=new Guid("374DE290-123F-4565-9164-39C4925E467B");
 if(SHGetKnownFolderPath(ref id,0x4000,IntPtr.Zero,out var p)!=0)return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
 try{return Marshal.PtrToStringUni(p);}finally{Marshal.FreeCoTaskMem(p);}
 }
 static readonly string downloads=KnownDownloads();
 public static DevicePaths Here()=>new(Path.TrimEndingDirectorySeparator(Home),downloads,
 Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
 Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Environment.MachineName);
 public IEnumerable<(string name,string dir)> Folders(){
 yield return ("%APPDIR%",App);yield return ("%DOWNLOADS%",Downloads);yield return ("%DESKTOP%",Desktop);
 yield return ("%DOCUMENTS%",Documents);yield return ("%USERPROFILE%",Profile);
 }
 public static bool Inside(string path,string parent){
 if(string.IsNullOrEmpty(parent))return false;
 var rel=Path.GetRelativePath(parent,path);
 return !Path.IsPathRooted(rel)&&rel!=".."&&!rel.StartsWith(@"..\",StringComparison.Ordinal);
 }
 public string Resolve(string s){
 if(string.IsNullOrWhiteSpace(s))throw new ArgumentException("目录不能为空");
 s=s.Trim().Replace('/','\\');
 foreach(var (key,dir) in Folders()){
 if(!s.Equals(key,StringComparison.OrdinalIgnoreCase)&&!s.StartsWith(key+@"\",StringComparison.OrdinalIgnoreCase))continue;
 if(string.IsNullOrEmpty(dir))throw new ArgumentException("当前用户没有此系统文件夹");
 var resolved=Path.GetFullPath(Path.Combine(dir,s[key.Length..].TrimStart('\\')));
 if(!Inside(resolved,dir))throw new ArgumentException("目录超出系统变量指定的范围");
 return Path.TrimEndingDirectorySeparator(resolved);
 }
 if(s.StartsWith('%')||s.StartsWith(@"\\?\")||s.StartsWith(@"\\.\")||s.IndexOfAny(Path.GetInvalidPathChars())>=0||
 (Path.IsPathRooted(s)&&!Path.IsPathFullyQualified(s))||s.Contains(':')&&s.LastIndexOf(':')!=1)
 throw new ArgumentException("请填写完整路径、相对路径或支持的系统变量");
 var path=Path.GetFullPath(s,App);
 if(!Path.IsPathRooted(s)&&!Inside(path,App))throw new ArgumentException("相对路径必须位于程序目录内");
 return Path.TrimEndingDirectorySeparator(path);
 }
 public string Adapt(string value,string fallback,bool portable){
 if(string.IsNullOrEmpty(value))return value;
 var path=Resolve(value);
 foreach(var (key,dir) in Folders()){
 if(!Inside(path,dir))continue;
 var rel=Path.GetRelativePath(dir,path);
 if(portable&&key=="%USERPROFILE%")break;
 if(key=="%APPDIR%"&&portable&&(rel=="."||Inside(path,Path.Combine(App,"Data"))))break;
 return rel=="."?key:Path.Combine(key,rel);
 }
 if(portable||!Directory.Exists(Path.GetPathRoot(path)))return fallback;
 return value;
 }
}
partial class Config {
 public void AdaptPaths(DevicePaths origin,bool portable){
 Root=origin.Adapt(Root,@".\Downloads",portable);
 foreach(var r in Repos)if(r.Custom!="")r.Custom=origin.Adapt(r.Custom,Path.Combine(@".\Downloads","Custom",Safe(r.Name)),portable);
 }
}
partial class Store {
 public void Batch(Dictionary<string,object> data){
 using var tx=db.BeginTransaction();
 foreach(var pair in data){
 using var cmd=db.CreateCommand();cmd.Transaction=tx;
 cmd.CommandText="insert or replace into kv values($k,$v)";
 cmd.Parameters.AddWithValue("$k",pair.Key);cmd.Parameters.AddWithValue("$v",Serialize(pair.Value));cmd.ExecuteNonQuery();
 }
 tx.Commit();
 }
 public void SnapshotTo(string path){
 using var dst=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path,Pooling=false}.ToString());
 dst.Open();db.BackupDatabase(dst);
 }
}
partial class Engine {
 public bool TokenUnavailable;
 public bool HasToken=>Db.Read("token","")!=""&&!TokenUnavailable;
 static string ProtectToken(string token)=>token==""?"":Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token),null,DataProtectionScope.CurrentUser));
 static string UnprotectToken(string token)=>token==""?"":Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(token),null,DataProtectionScope.CurrentUser));
 void AdaptOnMove(){
 var origin=Db.Read<DevicePaths>("device",null);var here=DevicePaths.Here();
 if(origin==here)return;
 if(origin==null){Db.Save("device",here);return;}
 var moved=Clone(C);moved.AdaptPaths(origin,origin.Machine!=here.Machine||origin.Profile!=here.Profile);
 SystemTasks.Check(moved);
 var updated=Files.Select(f=>{
 var r=moved.Repos.Find(r=>r.Id==f.Repo);
 if(r==null)return f;
 var dest=Path.Combine(moved.PackageDir(r,f.Tag,f.Platform),Path.GetFileName(f.Path));
 if(!File.Exists(dest))return f;
 if(Paths.Equals(f.Path,dest))return f;
 try{if(!Regular(dest))return f;using var stream=File.OpenRead(dest);if(!Paths.Equals(f.Hash,Convert.ToHexString(SHA256.HashData(stream))))return f;}
 catch(IOException){return f;}catch(UnauthorizedAccessException){return f;}
 return f with {Path=dest,External=true};
 }).ToList();
 Db.Batch(new(){["device"]=here,["config"]=moved,["files"]=updated,["registered"]=false});
 C=moved;Files=updated;Log("便携迁移","已按当前电脑重新定位下载目录，请检查设置并保存以同步计划任务。");
 }
}



