partial class Engine {
 // Compare only verified packages for a repository with its own historical global folders.
 internal async Task<List<Duplicate>> CrossCopies(Action<string> progress,CancellationToken ct,Repo only=null){
 var results=new List<Duplicate>();
 var seen=new HashSet<string>(Paths);
 foreach(var r in C.Repos.Where(x=>x.Custom!=""&&(only==null||x.Id==only.Id))){
 foreach(var f in Files.Where(x=>x.Repo==r.Id).ToArray()){
 ct.ThrowIfCancellationRequested();
 var current=C.PackageDir(r,f.Tag,f.Platform);
 var global=Path.Combine(C.Base,Safe(r.Name));
 var dirs=new[]{Path.Combine(C.Base,f.Platform,Safe(r.Name)),Path.Combine(global,f.Platform),
 Path.Combine(global,Safe(f.Tag),f.Platform),global,Path.Combine(C.Base,f.Platform)};
 if(!Directory.Exists(current))continue;
 CheckTree(current);
 var historical=dirs.Distinct(Paths).Where(d=>!Paths.Equals(d,current)&&Directory.Exists(d)).ToArray();
 if(historical.Length==0)continue;
 if(!Packages.Contains(Path.GetExtension(f.Path)))continue;
 var source=Regular(f.Path)?f.Path:null;
 if(source==null)continue;
 var size=new FileInfo(source).Length;
 var keep=C.Owns(r,f)&&Paths.Equals(await Hash(source,ct),f.Hash)?source:
 await FindVerified(Path.Combine(current,Path.GetFileName(f.Path)),size,f.Hash,ct);
 if(keep==null)continue;
 foreach(var dir in historical){
 CheckTree(dir);progress(dir);
 foreach(var item in PackagesIn(dir)){
 ct.ThrowIfCancellationRequested();
 if(item.Length!=size||!Paths.Equals(item.Extension,Path.GetExtension(keep))||seen.Contains(item.FullName))continue;
 if(Files.Any(x=>Paths.Equals(x.Path,item.FullName)&&(x.Repo!=r.Id||C.Owns(r,x)||!Paths.Equals(x.Hash,f.Hash))))continue;
 if(!Paths.Equals(await Hash(item.FullName,ct),f.Hash))continue;
 results.Add(new(keep,item.FullName,f.Hash,size,r.Id));seen.Add(item.FullName);
 }
 }
 }
 }
 return results;
 }
}
partial class Desk {
 async Task CheckCustomCopies(Repo r){
 if(r.Custom==""||E.Busy)return;
 E.Busy=true;
 List<Duplicate> matches;
 try{matches=await E.CrossCopies(_=>{},default,r);}
 catch(Exception ex){E.Log(r.Name,"未完成跨目录检查 · "+ex.Message);return;}
 finally{E.Busy=false;}
 if(matches.Count>0&&MessageBox.Show(this,$"独立目录中的安装包在全局目录还有 {matches.Count} 个相同副本。现在查看并选择要清理的文件吗？","发现跨目录副本",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
 await LocalTools(true,r);
 }
}
