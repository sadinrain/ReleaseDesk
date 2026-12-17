record LayoutMove(Entry Source,string Target,bool Reuse);
partial class Engine {
 static void CheckTree(string path){
 for(var dir=new DirectoryInfo(path);dir!=null;dir=dir.Parent)
 if(dir.Exists&&(dir.Attributes&FileAttributes.ReparsePoint)!=0)
 throw new IOException("目录包含链接，无法安全迁移\n"+dir.FullName);
 }
 internal async Task<List<LayoutMove>> PlanLayout(Config target){
 SystemTasks.Check(target);
 var plan=new List<LayoutMove>();
 var reserved=new Dictionary<string,string>(Paths);
 foreach(var f in Files){
 var old=C.Repos.Find(r=>r.Id==f.Repo);
 var next=target.Repos.Find(r=>r.Id==f.Repo);
 if(old==null||next==null||!C.Owns(old,f))continue;
 var dir=target.PackageDir(next,f.Tag,f.Platform);
 if(Paths.Equals(dir,Path.GetDirectoryName(f.Path)))continue;
 CheckTree(Path.GetDirectoryName(f.Path));CheckTree(dir);
 if(!Packages.Contains(Path.GetExtension(f.Path))||!Regular(f.Path)||!Paths.Equals(await Hash(f.Path),f.Hash))
 throw new IOException("文件缺失、已修改或不是普通安装包，未迁移\n"+f.Path);
 var dest=Path.Combine(dir,Path.GetFileName(f.Path));
 var match=reserved.FirstOrDefault(x=>Paths.Equals(x.Value,f.Hash)&&Paths.Equals(Path.GetDirectoryName(x.Key),dir)&&Paths.Equals(Path.GetExtension(x.Key),Path.GetExtension(dest))).Key;
 match??=await FindVerified(dest,new FileInfo(f.Path).Length,f.Hash,default);
 if(match!=null)dest=match;
 else{
 var stem=Path.GetFileNameWithoutExtension(dest);var ext=Path.GetExtension(dest);
 for(int n=2;reserved.ContainsKey(dest)||File.Exists(dest)||Directory.Exists(dest);n++)
 dest=Path.Combine(dir,$"{stem} ({n}){ext}");
 }
 reserved[dest]=f.Hash;
 plan.Add(new(f,dest,match!=null));
 }
 return plan;
 }
 internal async Task<string> ApplyLayout(Config target,List<LayoutMove> plan,Dictionary<string,object> changes=null){
 var previousRoot=C.Base;var updated=new List<Entry>(Files);
 var created=new List<string>();var dirs=new HashSet<string>(Paths);
 var locks=new Dictionary<string,FileStream>(Paths);
 try{
 foreach(var m in plan){
 var f=m.Source;var dir=Path.GetDirectoryName(m.Target);
 CheckTree(dir);CheckTree(Path.GetDirectoryName(f.Path));
 if(!Regular(f.Path)||!Paths.Equals(await Hash(f.Path),f.Hash))throw new IOException("预览后源文件发生变化\n"+f.Path);
 if(!m.Reuse){
 for(var d=new DirectoryInfo(dir);d!=null&&!d.Exists;d=d.Parent)dirs.Add(d.FullName);
 Directory.CreateDirectory(dir);
 using var src=File.OpenRead(f.Path);
 using var dst=new FileStream(m.Target,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true);
 created.Add(m.Target);
 await src.CopyToAsync(dst);
 }
 if(!Regular(m.Target))throw new IOException("目标不可用\n"+m.Target);
 if(!locks.ContainsKey(m.Target))locks[m.Target]=File.OpenRead(m.Target);
 if(!Paths.Equals(await Hash(m.Target),f.Hash))throw new IOException("目标校验失败\n"+m.Target);
 updated[Files.IndexOf(f)]=f with {Path=m.Target,External=f.External||m.Reuse};
 }
 if(changes==null)Db.CommitMove(target,updated);else{changes["files"]=updated;Db.Batch(changes);}
 C=target;Files=updated;
 }catch(Exception ex){
 foreach(var stream in locks.Values)stream.Dispose();
 var left=new List<string>();
 foreach(var path in created)try{File.Delete(path);}catch{left.Add(path);}
 foreach(var dir in dirs.OrderByDescending(x=>x.Length))try{Directory.Delete(dir,false);}catch{}
 if(left.Count>0)throw new IOException("原件与索引已保留，以下副本未能回滚\n"+string.Join("\n",left),ex);
 throw;
 }finally{foreach(var stream in locks.Values)stream.Dispose();}
 int kept=0;
 foreach(var m in plan.DistinctBy(x=>x.Source.Path,Paths)){
 var f=m.Source;
 if(updated.Any(x=>Paths.Equals(x.Path,f.Path)))continue;
 try{
 CheckTree(Path.GetDirectoryName(f.Path));
 using var guard=File.OpenRead(m.Target);
 if(!Regular(f.Path)||!Paths.Equals(await Hash(f.Path),f.Hash)||!Paths.Equals(await Hash(m.Target),f.Hash)){kept++;continue;}
 File.Delete(f.Path);
 var r=C.Repos.Find(x=>x.Id==f.Repo);
 if(r.Custom!="")continue;
 var d=new DirectoryInfo(Path.GetDirectoryName(f.Path));
 while(d!=null&&d.FullName.StartsWith(Path.TrimEndingDirectorySeparator(previousRoot)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)){
 if(Paths.Equals(d.FullName,C.Base)||C.Repos.Any(x=>x.Custom!=""&&Paths.Equals(C.Location(x),d.FullName)))break;
 try{d.Delete(false);}catch{break;}d=d.Parent;
 }
 }catch{kept++;}
 }
 return $"已更新 {plan.Count} 条记录，新建 {created.Count} 个文件，复用 {plan.Count-created.Count} 个文件，保留 {kept} 个未清理源副本。";
 }
}
partial class Desk {
 async Task<bool> ReviewLayout(Config target,Dictionary<string,object> changes=null){
 if(!CanEdit())return false;
 E.Busy=true;
 try{
 var plan=await E.PlanLayout(target);
 var preview=Input(string.Join("\n\n",plan.Select(x=>(x.Reuse?"[复用] ":"[迁移] ")+x.Source.Path+"\n→ "+x.Target)),13);
 preview.IsReadOnly=true;
 var w=new Window{Title="目录迁移预览",Owner=this,Width=760,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background};
 w.Content=new Border{Padding=new Thickness(20),Child=Stack(T($"将更新 {plan.Count} 条记录，复用 {plan.Count(x=>x.Reuse)} 个同内容文件。",17,TextColor,true),
 T("仅整理当前规则目录中已登记且校验通过的安装包，含扫描识别的文件。独立目录保持原规则。",13,Muted),
 preview,T(changes==null?"只保存目录设置。校验目标后清理原件和空目录，取消不会更改文件。":"确认后保存全部设置并迁移文件。取消不会更改文件或设置。",13,Muted),
 Row(B("取消",()=>w.DialogResult=false),B("确认迁移并保存",()=>w.DialogResult=true,true)))};
 if(w.ShowDialog()!=true)return false;
 Directory.CreateDirectory(target.Base);
 var result=await E.ApplyLayout(target,plan,changes);
 MessageBox.Show(this,result,"目录迁移完成");return true;
 }finally{E.Busy=false;}
 }
}
