record Duplicate(string Keep,string Copy,string Hash,long Bytes,string CrossRepo=null);
partial class Engine {
 static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
 static readonly HashSet<string> Packages=new(new[]{".apk",".exe",".msi",".msix",".msixbundle",".appx",".zip",".7z"},Paths);
 static bool Numbered(string path)=>Regex.IsMatch(Path.GetFileNameWithoutExtension(path),@" \(\d+\)$");
 static bool Regular(string path)=>File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
 static IEnumerable<FileInfo> PackagesIn(string dir){
 if(!Directory.Exists(dir))yield break;
 foreach(var f in new DirectoryInfo(dir).EnumerateFiles()){
 if(Packages.Contains(f.Extension)&&(f.Attributes&FileAttributes.ReparsePoint)==0)yield return f;
 }}
 static async Task<string> FindVerified(string target,long size,string expected,CancellationToken token){
 if(string.IsNullOrEmpty(expected))return null;
 var dir=Path.GetDirectoryName(target);
 var options=PackagesIn(dir).Where(f=>f.Length==size&&Paths.Equals(f.Extension,Path.GetExtension(target)))
 .OrderBy(f=>Numbered(f.Name)).ThenByDescending(f=>Paths.Equals(target,f.FullName)).ThenBy(f=>f.Name,Paths);
 foreach(var f in options){
 token.ThrowIfCancellationRequested();
 try{if(Paths.Equals(expected,await Hash(f.FullName,token)))return f.FullName;}
 catch(FileNotFoundException){}
 }
 return null;
 }
 void StoreIndex(List<Entry> next){
 Db.Save("files",next);Files=next;
 }
 bool Bind(Entry match){
 var next=new List<Entry>(Files);
 bool managed=next.Any(x=>Paths.Equals(x.Path,match.Path)&&x.Hash==match.Hash&&!x.External&&x.Repo==match.Repo);
 match=match with {External=!managed};
 if(next.Contains(match))return false;
 next.RemoveAll(x=>Paths.Equals(x.Path,match.Path)&&x.Repo==match.Repo&&x.Platform==match.Platform&&x.Hash==match.Hash);
 next.RemoveAll(x=>x.Repo==match.Repo&&x.Key==match.Key&&!File.Exists(x.Path));
 next.Add(match);StoreIndex(next);return true;
 }
 internal async Task<bool> Current(Repo r,Release l,Pick p,string downloadedHash=null,CancellationToken ct=default,HashSet<string> verified=null,bool inspectOnly=false){
 var a=p.File;string key=Key(l,a);
 string expected=downloadedHash;
 if(expected==null){
 if(a.digest?.StartsWith("sha256:",StringComparison.OrdinalIgnoreCase)==true)expected=a.digest[7..];
 else expected=Files.LastOrDefault(x=>Paths.Equals(x.Repo,r.Id)&&x.Key==key)?.Hash;
 }
 var found=await FindVerified(Target(r,l,p),a.size,expected,ct);
 if(found==null)return false;if(inspectOnly)return true;verified?.Add(found);
 if(Bind(new(r.Id,p.Platform,l.tag_name,key,found,expected.ToUpperInvariant())))Log(r.Name,"已识别本地文件 · "+found,"","文件管理",r,"识别已有安装包");
 return true;
 }
 public async Task<string> ScanLocal(Action<string> progress,CancellationToken ct,Func<Repo,Task<Release>> lookup=null,bool offline=false){
 if(Busy)throw new Exception("当前有任务正在运行");
 Busy=true;LocalOnly=offline;
 int repaired=0,online=0,cachedCount=0,errors=0,restricted=0,network=0,unmatched=0,unknown=0;
 var verified=new HashSet<string>(Paths);
 try{
 foreach(var r in C.Repos.ToArray()){
 ct.ThrowIfCancellationRequested();progress(r.Name);
 try{
 int before=verified.Count;
 foreach(var f in Files.Where(x=>Paths.Equals(x.Repo,r.Id)).ToArray()){
 ct.ThrowIfCancellationRequested();
 if(C.Owns(r,f)&&Regular(f.Path)&&await Hash(f.Path,ct)==f.Hash){verified.Add(f.Path);continue;}
 var parts=f.Key.Split('/');
 if(parts.Length<3||!long.TryParse(parts[2],out long bytes))continue;
 var path=await FindVerified(Path.Combine(C.PackageDir(r,f.Tag,f.Platform),Path.GetFileName(f.Path)),bytes,f.Hash,ct);
 if(path!=null){verified.Add(path);if(Bind(f with {Path=path,Repo=r.Id}))repaired++;}
 }
 Release l=null;string reason=null;
 if(!offline){
 try{l=await (lookup==null?Fetch(r,ct:ct):lookup(r)).WaitAsync(ct);}
 catch(Exception ex)when(!ct.IsCancellationRequested){
 reason=Failure(ex);
 if(reason=="API 限流")restricted++;else if(reason=="网络异常")network++;else errors++;
 Log(r.Name,"在线核对 · "+ex.Message);
 }}
 bool fallback=l==null;
 var snapshot=Snapshot(r);
 if(fallback)l=snapshot?.Value;
 if(l==null){
 unknown++;State[r.Id]=reason??"本地已核对";
 Log(r.Name,$"本地校验 {verified.Count-before} 个文件 · 无发布缓存，未判断版本");continue;
 }
 bool cached=fallback||lookup==null&&Cached.Contains(r.Id);
 if(cached)cachedCount++;else online++;
 Releases[r.Id]=l;
 var picks=Match(r,l);int n=0;
 foreach(var p in picks)if(await Current(r,l,p,null,ct,verified))n++; if(picks.Count==0)unmatched++;
 State[r.Id]=reason??(picks.Count==0?"未匹配安装包":fallback?"本地已核对":n==picks.Count?"已是最新":"有更新");
 var source=cached?$"缓存 {snapshot?.At.ToLocalTime():MM-dd HH:mm}":"在线";
 Log(r.Name,$"{source} · {l.tag_name} 匹配 {n}/{picks.Count}"+(fallback?" · 未判断远程更新":""),l.html_url);
 }catch(Exception e)when(!ct.IsCancellationRequested){errors++;State[r.Id]=Failure(e);Log(r.Name,"本地扫描失败 · "+e.Message);}
 }
 var summary=$"已扫描 {C.Repos.Count} 个仓库，校验通过 {verified.Count} 个本地文件，修复路径 {repaired} 条。\n在线核对 {online} 个，使用缓存 {cachedCount} 个，无发布信息 {unknown} 个。";
 if(restricted>0)summary+=$"\nAPI 限流影响 {restricted} 个仓库。{PauseMessage}。";
 if(network>0)summary+=$"\n网络异常 {network} 个仓库，已保留本地记录。";
 if(unmatched>0)summary+=$"\n未匹配安装包 {unmatched} 个仓库，请检查筛选规则。";
 if(errors>0)summary+=$"\n其他异常 {errors} 个仓库，详见更新记录。";
 return summary+(offline?"\n离线扫描未访问 GitHub，不判断远程更新。":"\n本次没有下载安装包。");
 }finally{Busy=false;Db.Save("state",State);Refresh();LocalOnly=false;}
 }
 IEnumerable<string> ActiveDirs(){
 foreach(var r in C.Repos){
 var root=C.Location(r);
 if(!Directory.Exists(root))continue;
 if(r.Custom==""&&C.Layout==2){
 foreach(var sub in new DirectoryInfo(root).EnumerateDirectories()){
 if((sub.Attributes&FileAttributes.ReparsePoint)!=0)continue;
 foreach(var platform in new[]{"Android","Windows"})yield return C.PackageDir(r,sub.Name,platform);
 }
 }else foreach(var platform in new[]{"Android","Windows"})yield return C.PackageDir(r,"",platform);
 }}
 public async Task<List<Duplicate>> Duplicates(Action<string> progress,CancellationToken ct){
 var result=new List<Duplicate>();
 foreach(var dir in ActiveDirs().Distinct(Paths)){
 ct.ThrowIfCancellationRequested();
 if(!Directory.Exists(dir)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
 progress(dir);
 foreach(var group in PackagesIn(dir).Where(f=>f.Length>0).GroupBy(f=>(f.Length,f.Extension.ToUpperInvariant())).Where(g=>g.Count()>1)){
 var seen=new Dictionary<string,string>();
 foreach(var f in group.OrderBy(f=>Numbered(f.Name)).ThenBy(f=>f.Name.Length).ThenBy(f=>f.Name,Paths)){
 ct.ThrowIfCancellationRequested();
 var hash=await Hash(f.FullName,ct);
 if(!seen.TryAdd(hash,f.FullName))result.Add(new(seen[hash],f.FullName,hash,f.Length));
 }
 }}
 var cross=await CrossCopies(progress,ct);
 var protectedPaths=cross.Select(x=>x.Keep).ToHashSet(Paths);
 var historical=cross.Select(x=>x.Copy).ToHashSet(Paths);
 result.RemoveAll(x=>protectedPaths.Contains(x.Copy)||historical.Contains(x.Copy)||historical.Contains(x.Keep));
 result.AddRange(cross);
 return result;
 }
 internal async Task Recycle(Duplicate pair,Action<string> send){
 if(pair.CrossRepo!=null){
 var repo=C.Repos.Find(x=>x.Id==pair.CrossRepo);
 if(repo==null||!(await CrossCopies(_=>{},default,repo)).Contains(pair))throw new IOException("跨目录副本或仓库设置已变化");
 }else if(!Paths.Equals(Path.GetDirectoryName(pair.Copy),Path.GetDirectoryName(pair.Keep))||
 !ActiveDirs().Any(dir=>Paths.Equals(dir,Path.GetDirectoryName(pair.Copy))))throw new IOException("目录已变化");
 if(Paths.Equals(pair.Keep,pair.Copy)||
 !Regular(pair.Keep)||!Regular(pair.Copy))throw new IOException("文件位置已变化，请重新扫描");
 using var guard=File.OpenRead(pair.Keep);
 if(Convert.ToHexString(await SHA256.HashDataAsync(guard))!=pair.Hash||await Hash(pair.Copy)!=pair.Hash)
 throw new IOException("文件内容已变化，已跳过");
 var rows=Files.Where(f=>Paths.Equals(f.Path,pair.Copy)).ToList();
 var next=Files.Except(rows).ToList();
 foreach(var f in rows.Where(x=>x.Hash==pair.Hash)){
 if(!next.Any(x=>x.Repo==f.Repo&&x.Key==f.Key&&Paths.Equals(x.Path,pair.Keep)&&x.Hash==pair.Hash))
 next.Add(f with {Path=pair.Keep,External=true});
 }
 send(pair.Copy);
 if(File.Exists(pair.Copy))throw new IOException("移入回收站未完成");
 StoreIndex(next);
 if(pair.CrossRepo!=null){
 var dir=Path.GetDirectoryName(pair.Copy);
 if(Paths.Equals(dir,Path.Combine(C.Base,"Windows",Safe(C.Repos.First(x=>x.Id==pair.CrossRepo).Name)))||
 Paths.Equals(dir,Path.Combine(C.Base,"Android",Safe(C.Repos.First(x=>x.Id==pair.CrossRepo).Name)))){
 try{if(!C.Repos.Any(r=>r.Custom!=""&&Paths.Equals(C.Location(r),dir)))Directory.Delete(dir,false);}catch{}
 }
 }
 Log("重复文件清理","已移入回收站 · "+pair.Copy+"   保留 · "+pair.Keep);
 }
}
