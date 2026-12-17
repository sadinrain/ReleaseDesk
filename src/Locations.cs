partial class Config {
 public string Location(Repo r){
 if(PlatformFirst(r))return Base;
 if(r.Custom=="")return Path.GetFullPath(Path.Combine(Base,Safe(r.Name)));
 return DevicePaths.Here().Resolve(r.Custom);
 }
 public bool PlatformFirst(Repo r)=>r.Custom==""&&Layout>=3&&r.ByPlatform!=false;
 public string PackageDir(Repo r,string tag,string platform){
 if(platform is not ("Android" or "Windows"))throw new InvalidDataException("未知平台");
 if(PlatformFirst(r))return Layout==3?Path.Combine(Base,platform,Safe(r.Name)):Path.Combine(Base,platform);
 var dir=Location(r);
 if(r.Custom==""&&Layout==2)dir=Path.Combine(dir,Safe(tag));
 if(r.ByPlatform??(r.Custom!=""||Layout!=0))dir=Path.Combine(dir,platform);
 return dir;
 }
 public bool Owns(Repo r,Entry f)=>f.Repo==r.Id&&string.Equals(Path.GetDirectoryName(f.Path),PackageDir(r,f.Tag,f.Platform),StringComparison.OrdinalIgnoreCase);
}
partial class Engine {
 public async Task<string> Relocate(Repo old,Repo next){
 if(Busy)throw new Exception("当前有任务正在运行");
 Busy=true;
 var moves=new List<(Entry src,Entry dst)>();
 int skipped=0,retained=0;
 try{
 var cfg=Clone(C);cfg.Repos[C.Repos.IndexOf(old)]=next;
 var updated=new List<Entry>(Files);
 foreach(var f in Files.Where(x=>!x.External&&C.Owns(old,x))){
 var dest=Path.Combine(C.PackageDir(next,f.Tag,f.Platform),Path.GetFileName(f.Path));
 if(string.Equals(dest,f.Path,StringComparison.OrdinalIgnoreCase))continue;
 if(!File.Exists(f.Path)||await Hash(f.Path)!=f.Hash){skipped++;continue;}
 if(File.Exists(dest)||Directory.Exists(dest))throw new IOException("目标存在同名文件，迁移已取消，原文件保留。\n"+dest);
 Directory.CreateDirectory(Path.GetDirectoryName(dest));
 using(var input=File.OpenRead(f.Path))
 using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true)){
 var entry=f with {Path=dest};
 moves.Add((f,entry));updated[Files.IndexOf(f)]=entry;
 await input.CopyToAsync(output);
 }
 if(await Hash(dest)!=f.Hash)throw new IOException("迁移校验失败："+dest);
 }
 Db.CommitMove(cfg,updated);Files=updated;C=cfg;
 }catch(Exception ex){
 foreach(var pair in moves)try{if(await Hash(pair.dst.Path)==pair.src.Hash)File.Delete(pair.dst.Path);}catch{}
 Busy=false;Log(old.Name,"迁移失败 · "+ex.Message);throw;
 }
 try{
 foreach(var pair in moves){
 try{if(await Hash(pair.src.Path)==pair.src.Hash&&await Hash(pair.dst.Path)==pair.src.Hash)File.Delete(pair.src.Path);else retained++;}
 catch{retained++;}
 }
 string result=$"已迁移 {moves.Count} 个文件，跳过 {skipped} 个缺失或已修改文件，保留 {retained} 个源副本。";
 Log(next.Name,result);return result;
 }finally{Busy=false;}
 }
}


