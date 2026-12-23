partial class Engine {
 void RetentionLog(Repo repo,string action,string details,bool failed=false)=>
  Log(repo.Name,details,"","文件管理",repo,action,failed);

 // A legacy success message identifies the release asset, but cannot establish
 // ownership of a particular copy after a scan, migration or deduplication.
 internal bool HistoricalDownload(Entry file){
  var parts=file.Key?.Split('/');
  if(parts?.Length!=5||!Paths.Equals(parts[4],"sha256:"+file.Hash))return false;
  var name=Path.GetFileName(file.Path);
  var url=$"https://github.com/{file.Repo}/releases/tag/{Uri.EscapeDataString(file.Tag)}";
  return Logs.Any(log=>log.Category=="下载"
   ? log.Event=="下载完成"&&!log.Error&&log.RepoId==file.Repo&&log.Platform==file.Platform&&
     log.Tag==file.Tag&&log.AssetKey==file.Key&&Paths.Equals(log.Location,file.Path)
   : log.Category==null&&log.Url==url&&log.Message==$"{file.Tag} · {name} · 下载成功");
 }

 async Task<string> ProtectionReason(Repo repo,Entry file){
  if(!C.Owns(repo,file))return "已离开当前下载目录";
  if(Files.Count(x=>Paths.Equals(x.Path,file.Path))!=1)return "路径被多条记录引用";
  if(!Packages.Contains(Path.GetExtension(file.Path))||!Regular(file.Path))return "文件缺失或不是普通安装包";
  CheckTree(Path.GetDirectoryName(file.Path));
  if(!Paths.Equals(await Hash(file.Path),file.Hash))return "文件内容已变化";
  return null;
 }

 internal async Task<List<Entry>> ReviewableFiles(){
  var result=new List<Entry>();
  foreach(var file in Files.Where(x=>x.External&&HistoricalDownload(x)).ToArray()){
   var repo=C.Repos.Find(x=>x.Id==file.Repo);
   if(repo==null||!File.Exists(file.Path))continue;
   try{
    var reason=await ProtectionReason(repo,file);
    if(reason==null)result.Add(file);
    else RetentionLog(repo,"跳过历史安装包",reason+" · "+file.Path);
   }catch(Exception ex){RetentionLog(repo,"历史安装包校验失败",file.Path+" · "+ex.Message,true);}
  }
  return result;
 }

 internal async Task ManageHistory(IReadOnlyList<Entry> selected){
  var changes=new Dictionary<Entry,Entry>();
  foreach(var file in selected){
   var repo=C.Repos.Single(r=>r.Id==file.Repo);
   if(!file.External||!Files.Contains(file)||!HistoricalDownload(file))
    throw new IOException("历史记录已变化，请重新核对。");
   var reason=await ProtectionReason(repo,file);
   if(reason!=null)throw new IOException(reason+" · "+file.Path);
   changes[file]=file with {External=false};
  }
  StoreIndex(Files.Select(file=>changes.GetValueOrDefault(file,file)).ToList());
  var approved=changes.Values.ToHashSet();
  foreach(var group in approved.GroupBy(f=>f.Repo)){
   var repo=C.Repos.Single(r=>r.Id==group.Key);
   foreach(var file in group)RetentionLog(repo,"已纳入版本管理",file.Path);
   if(C.Keep==0)continue;
   var release=Snapshot(repo)?.Value;
   if(release==null||Releases.TryGetValue(repo.Id,out var known)&&known.id!=release.id){
    RetentionLog(repo,"跳过旧版本清理","缺少一致的发布缓存，等待下次下载");
    continue;
   }
   try{await CleanRelease(repo,release,approved);}
   catch(Exception ex){RetentionLog(repo,"清理失败",ex.Message,true);}
  }
 }

 async Task CleanRelease(Repo repo,Release release,HashSet<Entry> selected=null){
  var picks=Match(repo,release);
  if(picks.Count==0){
   RetentionLog(repo,"跳过旧版本清理","当前发布没有匹配的安装包");
   return;
  }
  foreach(var pick in picks){
   var key=Key(release,pick.File);
   var current=Files.LastOrDefault(f=>f.Repo==repo.Id&&f.Platform==pick.Platform&&
    f.Tag==release.tag_name&&f.Key==key&&C.Owns(repo,f)&&File.Exists(f.Path));
   // Verify the exact retained path. A same-content sibling could itself be scheduled for deletion.
   var digest=pick.File.digest;
   var expected=digest?.StartsWith("sha256:",StringComparison.OrdinalIgnoreCase)==true?digest[7..]:current?.Hash;
   if(current!=null)CheckTree(Path.GetDirectoryName(current.Path));
   if(current==null||!Regular(current.Path)||new FileInfo(current.Path).Length!=pick.File.size||
      !Paths.Equals(await Hash(current.Path),expected)){
    RetentionLog(repo,"跳过旧版本清理","当前安装包未全部核验 · "+pick.File.name);
    return;
   }
   if(selected!=null&&Files.Any(f=>selected.Contains(f)&&f.Repo==repo.Id&&f.Platform==pick.Platform&&
      f.Tag!=release.tag_name&&Files.IndexOf(f)>Files.IndexOf(current))){
    RetentionLog(repo,"跳过旧版本清理","发布缓存与索引顺序不一致，等待下次下载");
    return;
   }
  }
  await Clean(repo,release.tag_name,picks.Select(p=>p.Platform).Distinct(),selected);
 }

 internal async Task Clean(Repo repo,string currentTag,IEnumerable<string> platforms,HashSet<Entry> selected=null){
  if(C.Keep<=0)return;
  foreach(var platform in platforms){
   var entries=Files.Where(f=>f.Repo==repo.Id&&f.Platform==platform).Reverse().ToArray();
   var keep=entries.Where(f=>C.Owns(repo,f)&&File.Exists(f.Path)).Select(f=>f.Tag)
    .Prepend(currentTag).Distinct().Take(C.Keep).ToHashSet();
   foreach(var file in entries.Where(f=>!keep.Contains(f.Tag)&&(selected==null||selected.Contains(f)))){
    var detail=$"{platform} · {file.Tag} · {file.Path}";
    try{
     var reason=file.External
      ? HistoricalDownload(file)?"历史副本待确认，请在「管理历史安装包」中核对":"外部文件受保护"
      : await ProtectionReason(repo,file);
     if(reason!=null){
      RetentionLog(repo,"跳过旧版本清理",reason+" · "+detail);
      continue;
     }
     File.Delete(file.Path);
     Files.Remove(file);
     RetentionLog(repo,"已清理旧版本",detail);
    }catch(Exception ex){RetentionLog(repo,"清理失败",detail+" · "+ex.Message,true);}
   }
  }
  Db.Save("files",Files);
 }
}

partial class Desk {
 async Task ReviewHistoryFiles(){
  if(!CanEdit())return;
  E.Busy=true;
  try{
   var files=await E.ReviewableFiles();
   if(files.Count==0){MessageBox.Show(this,"没有可确认的历史安装包。");return;}
   var list=Stack(T("仅勾选你希望交给 ReleaseDesk 管理的文件。确认后会立即按保留版本数删除勾选项中的过期版本，今后下载时也会自动清理。",13,Muted));
   var buttons=Row();
   var window=Dialog("管理历史安装包",list,buttons);
   var choices=files.Select(file=>{
    var box=Check("",false);
    box.Content=Stack(T($"{file.Repo}   {file.Platform}   {file.Tag}",14),T(file.Path,12,Muted));
    list.Children.Add(Box(box));
    return (file,box);
   }).ToArray();
   buttons.Children.Add(B("取消",window.Close));
   buttons.Children.Add(B("纳入管理并应用保留设置",()=>{
    int count=choices.Count(x=>x.box.IsChecked==true);
    if(count==0){MessageBox.Show(window,"请先勾选安装包。");return;}
    var policy=C.Keep==0?"全部保留":$"每个平台保留最近 {C.Keep} 个版本，永久删除勾选项中的过期版本";
    if(MessageBox.Show(window,$"将管理 {count} 个文件。{policy}。确认继续？","确认版本管理",
       MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)window.DialogResult=true;
   },true));
   if(window.ShowDialog()!=true)return;
   await E.ManageHistory(choices.Where(x=>x.box.IsChecked==true).Select(x=>x.file).ToArray());
   MessageBox.Show(this,"已纳入版本管理。清理和跳过详情见更新记录。");
  }finally{E.Busy=false;E.Refresh();}
 }
}
