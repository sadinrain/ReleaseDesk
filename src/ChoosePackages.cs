partial class Desk {
 static Pick[] Installers(Release release)=>release.assets
  .Where(a=>Regex.IsMatch(a.name,@"\.(apk|exe|msi|msix|msixbundle|appx|zip|7z)$",RegexOptions.IgnoreCase))
  .Select(a=>new Pick(a.name.EndsWith(".apk",StringComparison.OrdinalIgnoreCase)?"Android":"Windows",a)).ToArray();
 Task Details(Repo repo)=>SelectFiles(new[]{repo},true);
 async Task<Release> ResolveRelease(Repo repo){
  var l=E.Paused?E.Snapshot(repo)?.Value??throw new Exception(E.PauseMessage):await E.Fetch(repo);
  E.Releases[repo.Id]=l;return l;
 }
 async Task SelectFiles(Repo[] repos,bool detail){
  if(repos.Length==0)return;
  if(E.Busy&&!E.Accepting&&!detail)throw new Exception("请等待当前检查或文件操作结束。");
  var choices=new List<(Job job,bool selected,bool exists,bool busy)>();
  var errors=new List<string>();Release release=null;
  foreach(var r in repos){
   try{
    var l=release=await ResolveRelease(r);
    var matches=Match(r,l).Select(p=>p.File.id).ToHashSet();
    foreach(var p in Installers(l)){
     bool preferred=matches.Contains(p.File.id);
     if(!detail&&!preferred)continue;
     bool busy=E.InQueue(r,l,p);
     bool exists=!busy&&await E.Current(r,l,p,inspectOnly:detail);
     if(!detail&&(exists||busy))continue;
     choices.Add((new(){R=r,L=l,P=p,Automatic=preferred},preferred&&!busy&&!exists,exists,busy));
    }
    if(!detail&&matches.Count>0&&!choices.Any(c=>c.job.R==r)&&!E.Jobs.Any(j=>!j.Done&&j.R.Id==r.Id))
     E.State[r.Id]="已是最新";
   }catch(Exception ex){
    errors.Add(r.Name+" · "+ex.Message);E.Log(r.Name,ex.Message,"","版本检查",r,Engine.Failure(ex),true);
   }
  }
  if(!detail&&errors.Count==0&&choices.Count==1){await Submit(new[]{choices[0].job});return;}
  if((!detail&&choices.Count==0)||(detail&&release==null)){
   if(!E.Busy)E.Db.Save("state",E.State);RefreshWork();
   MessageBox.Show(this,errors.Count==0?"没有待下载的文件，已跳过现有文件和队列中的任务。":string.Join("\n",errors),"选择安装包");return;
  }
  var r0=repos[0];var list=Stack();var ops=Row();
  var w=Dialog(detail?"版本与文件":repos.Length==1?"选择安装包 · "+r0.Name:"选择要下载的更新",list,ops);
  w.Width=640;w.Height=Math.Min(w.Height,detail?700:Math.Min(660,300+choices.Count*73));
  if(detail){
   var versions=E.Files.Where(f=>f.Repo==r0.Id&&File.Exists(f.Path)).GroupBy(f=>f.Platform).Select(g=>g.Last());
   var summary=Stack(T(r0.Name+"   "+release.tag_name,18,TextColor,true),T(r0.Id,13,Muted));
   foreach(var v in versions)summary.Children.Add(T(v.Platform+"   "+v.Tag+"    "+v.Path,12,Muted));
   if(E.Paused||E.Cached.Contains(r0.Id))summary.Children.Add(T("使用缓存的发布信息",12,Muted));
   list.Children.Add(Box(summary));
  }
  list.Children.Add(Space(Label(detail?"仅本次下载所选文件。已存在的安装包默认不选，手动勾选后需确认重新下载。":"选择要加入队列的安装包。已跳过已有文件和排队中的任务。",13,Muted),2,6,2,12));
  if(errors.Count>0)list.Children.Add(T(string.Join("\n",errors),13,bad));
  var selectors=new List<(CheckBox box,Job job,bool exists)>();var files=Stack();
  foreach(var (j,selected,exists,busy) in choices.OrderByDescending(x=>x.selected)){
   var a=j.P.File;var box=Check("",selected);box.IsEnabled=!busy;
   string name=j.R.Name+" · "+j.P.Platform+"  "+j.L.tag_name+(busy?" · 任务中":exists?" · 已有文件":"");
   box.Content=Stack(Short(name,14,TextColor,true),Space(Short(a.name,12,Muted),0,4));box.ToolTip=a.name;
   box.HorizontalContentAlignment=HorizontalAlignment.Stretch;Accessible(box,name+" "+a.name);
   files.Children.Add(Rule(Columns((-1,box),(0,Label(Size(a.size),12,Muted))),files.Children.Count>0,6));
   selectors.Add((box,j,exists));
  }
  if(choices.Count==0)files.Children.Add(Box(T("此版本未提供支持的安装包。")));
  list.Children.Add(PanelCard(files));
  if(detail){
   var exp=new Expander{Header="查看发布说明",Content=Box(T(release.body??"无发布说明",13)),Margin=new(0,12,0,0)};
   exp.Template=(ControlTemplate)Prefs.Skins["Disclosure"];exp.Foreground=Blue;exp.Background=Paper;list.Children.Add(exp);
   ops.Children.Add(B("GitHub Release",()=>Open(release.html_url)));
  }
  ops.Children.Add(B("取消",w.Close));
  if(choices.Any(x=>!x.busy))ops.Children.Add(Btn("加入下载队列",async()=>{
   var selected=selectors.Where(x=>x.box.IsChecked==true).ToArray();
   if(selected.Length==0){MessageBox.Show(w,"请先勾选安装包。");return;}
   if(selected.Any(x=>x.exists)&&MessageBox.Show(w,"已选中本地已有的安装包，确认重新下载？相同内容不会保留两份。","重新下载",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   foreach(var x in selected)x.job.Force=x.exists;
   w.Close();await Submit(selected.Select(x=>x.job));
  },true));
  w.ShowDialog();
 }
 async Task Submit(IEnumerable<Job> requested){
  var batch=requested.Where(j=>!E.InQueue(j.R,j.L,j.P)).ToArray();
  if(batch.Length==0){MessageBox.Show(this,"所选文件已在下载队列中。");return;}
  if(batch.Any(j=>!C.Repos.Contains(j.R)))throw new Exception("仓库配置已更改，请重新选择文件。");
  if(E.Busy&&!E.Accepting)throw new Exception("请等待当前检查或文件操作结束。");
  var drain=E.Enqueue(batch);
  if(page!=3)GoTask(batch[0]);
  await drain;
 }
 async Task RetryJobs(IEnumerable<Job> failed,bool force=false){
  var retry=new List<Job>();
  foreach(var item in failed.ToArray()){
   var r=C.Repos.FirstOrDefault(x=>x.Id==item.R.Id)??throw new Exception("仓库已移除，无法重新下载。");
   retry.Add(new(){R=r,L=item.L,P=item.P,Force=force,Automatic=item.Automatic});
  }
  if(force&&MessageBox.Show(this,"重新下载这个安装包？相同内容不会保留两份。","重新下载",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  await Submit(retry);
 }
}
