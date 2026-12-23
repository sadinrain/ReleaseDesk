partial class Desk {
 public async Task Test(){
 string report=Path.Combine(AppContext.BaseDirectory,"checks.txt");
 void Record(string msg)=>File.AppendAllText(report,msg+"\n");
 void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);Record(msg);}
 File.WriteAllText(report,Home+"\n");
 for(int i=0;i<4;i++)Page(i);Page(0);
 var r=new Repo{Id="localsend/localsend",Name="LocalSend"};C.Repos.Add(r);Save();UpdateLayout();
 await Task.Delay(800);var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
 bmp.Render(this);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));using(var output=File.Create(Path.Combine(AppContext.BaseDirectory,"ui.png")))encoder.Save(output);
 E.Token="sample";Assert(E.Token=="sample","DPAPI");E.Token="";
 Assert(E.Db.Read("config",new Config()).Repos.Count==1,"SQLite");
 try{
 C.Startup=false;C.Times="08:00,20:00";SystemTasks.Register(C,true);Record("Task registered");
 }catch(Exception ex){Record("Task error: "+ex.Message);}
 finally{C.Daily=false;try{SystemTasks.Register(C);Record("Task removed");}catch(Exception ex){Record(ex.Message);}}
 var l=await E.Fetch(r);var picks=Match(r,l);
 Record(string.Join("\n",picks.Select(x=>x.File.name)));
 Assert(picks.Count==2&&picks.Any(x=>x.File.name.Contains("arm64"))&&picks.Any(x=>x.File.name.Contains("x86-64.exe")&&!x.File.name.Contains("CLI")),"Asset selection");
 C.Retry=1;C.Timeout=30;
 var win=picks.Single(x=>x.Platform=="Windows");
 var existing=E.Target(r,l,win);Directory.CreateDirectory(Path.GetDirectoryName(existing));File.WriteAllText(existing,"keep");
 await E.Run(C.Repos,true);
 Assert(File.ReadAllText(existing)=="keep","Protected existing file");
 Assert(E.Files.Count==2,string.Join("\n",E.Jobs.Select(x=>x.Status)));
 await E.Run(C.Repos,true,false,l);Assert(E.Jobs.Count==0,"Skipped verified files");
 var downloaded=E.Files.Single(x=>x.Platform=="Windows");
 var tmp=Path.Combine(Home,"test.part");
 File.Copy(downloaded.Path,tmp);
 using(var fs=File.OpenWrite(tmp))fs.SetLength(win.File.size-50000);
 await E.StreamFile(win.File,tmp,new());
 Assert(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(tmp)))==downloaded.Hash,"Partial file recovery");
 E.Files.Add(new(r.Id,"Windows","old","old",tmp,downloaded.Hash));
 E.Files.Reverse();
 var newer=l with {tag_name="new",id=l.id+1,assets=new[]{win.File}};
 C.Rename=true;
 await E.Run(new[]{r},true,true,newer);
 Assert(E.Files.Any(x=>x.Tag=="new"),"Manual download");
 C.Rename=false;
 await E.Run(new[]{r},true,true);
 Assert(File.Exists(tmp)&&File.Exists(downloaded.Path)&&E.Files.Any(x=>x.Tag==l.tag_name&&x.Path==downloaded.Path)&&File.ReadAllText(existing)=="keep","Retention and file ownership");
 C.Dark=true;Theme();Page(1);Tick();Page(0);Record("Dark theme");
 }
}

partial class Desk {
 public async Task TestLocations(){
 var report=Path.Combine(AppContext.BaseDirectory,"locations.txt");
 File.WriteAllText(report,"");
 void Expect(bool b,string s){if(!b)throw new Exception(s);File.AppendAllText(report,s+"\n");}
 Expect(Tray.Icon!=null&&Icon!=null&&System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath)!=null,"Window, EXE and tray icons");
 var r=JsonSerializer.Deserialize<Repo>("""{"Name":"Demo","Id":"test/demo"}""");
 C.Repos.Add(r);
 Expect(C.Layout==3&&C.PackageDir(r,"v2","Android")==Path.Combine(C.Base,"Android","Demo"),"Fresh platform first");
 C.Layout=1;
 Expect(C.PackageDir(r,"v2","Android")==Path.Combine(C.Base,"Demo","Android"),"1.0 fallback");
 C.Root=Path.Combine(Home,"global");C.Layout=2;
 Expect(C.PackageDir(r,"v1","Windows")==Path.Combine(C.Root,"Demo","v1","Windows"),"Global version folders");
 var next=Clone(r);next.Custom=Path.Combine(Home,"custom");
 Expect(C.PackageDir(next,"v2","Android")==Path.Combine(next.Custom,"Android"),"Custom with platform");
 next.ByPlatform=false;
 Expect(C.PackageDir(next,"v2","Android")==next.Custom,"Custom flat");
 Entry Make(string tag,string name){
 var dir=C.PackageDir(r,tag,"Windows");Directory.CreateDirectory(dir);
 var f=Path.Combine(dir,name);File.WriteAllText(f,tag);
 var x=new Entry(r.Id,"Windows",tag,tag,f,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))));E.Files.Add(x);return x;}
 var a=Make("v1","one.exe");var b=Make("v2","two.exe");var modified=Make("v1","changed.exe");File.AppendAllText(modified.Path,"modified");
 Directory.CreateDirectory(next.Custom);var conflict=Path.Combine(next.Custom,"two.exe");File.WriteAllText(conflict,"mine");
 try{await E.Relocate(r,next);throw new Exception("collision missed");}catch(IOException){}
 Expect(File.ReadAllText(conflict)=="mine"&&File.Exists(a.Path)&&File.Exists(b.Path)&&!File.Exists(Path.Combine(next.Custom,"one.exe")),"Conflict rollback");
 File.Delete(conflict);await E.Relocate(r,next);
 Expect(!File.Exists(a.Path)&&!File.Exists(b.Path)&&File.Exists(modified.Path)&&File.Exists(conflict),"Move & preserve modified files");
 var round=Clone(C).Repos.Single();Expect(round.Custom==next.Custom&&round.ByPlatform==false&&E.Db.Read("config",new Config()).Repos.Single().Custom==next.Custom,"JSON and SQLite round trip");
 await E.Clean(next,"v2",new[]{"Windows"});
 Expect(File.Exists(conflict)&&File.Exists(modified.Path)&&!File.Exists(Path.Combine(next.Custom,"one.exe")),"Cleanup confined to active folder");
 var bad=Clone(next);bad.Custom=conflict;
 await E.Run(new[]{bad},true);
 Expect(E.State[bad.Id]=="目录或文件异常"&&E.Logs.Count>0,"Unavailable directory logged");
 bool opened=false;
 _=Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
 foreach(Window dialog in Application.Current.Windows.Cast<Window>().ToArray())if(dialog!=this){opened=dialog.Title=="编辑仓库";dialog.Close();}
 }));
 Editor(next);Expect(opened,"Editor opened");
 await TestLayouts(Expect);
 }
}


partial class Desk {
 async Task TestHistoricalRetention(Repo repo,Release release,Entry old,Action<bool,string> verify){
  var original=E.Files.ToList();
  var name=Path.GetFileName(old.Path);
  var legacy=new Log(Engine.Stamp(),repo.Name,$"v1 · {name} · 下载成功",$"https://github.com/{repo.Id}/releases/tag/v1");
  verify((await E.ReviewableFiles()).Count==0,"Scanned files alone are never candidates");
  E.Logs.Insert(0,legacy with {Url="https://github.com/other/repo/releases/tag/v1"});
  verify(!E.HistoricalDownload(old),"Reject unrelated legacy history");
  var completed=new Log(Engine.Stamp(),repo.Name,"","", "下载",repo.Id,"下载完成",old.Platform,old.Tag,name,old.Key,Location:old.Path);
  E.Logs.Insert(0,completed with {Event="复用已有文件"});
  verify(!E.HistoricalDownload(old),"Reuse is not a download");
  E.Logs.Insert(0,completed);
  verify(E.HistoricalDownload(old)&&!E.HistoricalDownload(old with {Path=old.Path+".apk"}),"Structured history requires matching location");
  E.Logs.Remove(completed);
  E.Logs.Insert(0,legacy);
  var candidates=await E.ReviewableFiles();
  verify(candidates.SequenceEqual(new[]{old}),"Legacy success and matching GitHub digest allow manual review");
  await E.Clean(repo,"v2",new[]{"Android"});
  verify(File.Exists(old.Path)&&E.Logs.First().Message.Contains("待确认"),"Matching external copy still requires confirmation");
  E.Files.Add(old with {Repo="other/repo"});
  verify((await E.ReviewableFiles()).Count==0,"Shared path excluded");
  E.Files.RemoveAt(E.Files.Count-1);
  var bytes=File.ReadAllBytes(old.Path);
  File.AppendAllText(old.Path,"changed");
  try{await E.ManageHistory(candidates);throw new Exception("Changed sample accepted");}catch(IOException){}
  verify(E.Files.Single().External&&File.Exists(old.Path),"Changed after preview stays external");
  File.WriteAllBytes(old.Path,bytes);
  var latest=release with {id=2,tag_name="v2",assets=new[]{release.assets[0] with {id=2,name="demo-v2.apk"}}};
  var path=Path.Combine(repo.Custom,"demo-v2.apk");
  File.WriteAllText(path,"verified new package");
  var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
  var asset=latest.assets[0] with {size=new FileInfo(path).Length,digest="sha256:"+digest};
  latest=latest with {assets=new[]{asset}};
  E.Files.Add(new(repo.Id,old.Platform,"v2",Key(latest,asset),path,digest));
  var untouched=Path.Combine(repo.Custom,"unselected.apk");
  File.WriteAllBytes(untouched,bytes);
  E.Files.Add(old with {Path=untouched,Tag="v0",External=false});
  E.TestRequest=(_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(Serialize(latest))});
  await E.Fetch(repo,fresh:true);
  E.TestRequest=null;
  E.Releases[repo.Id]=latest;
  await E.ManageHistory(candidates);
  verify(!File.Exists(old.Path)&&File.Exists(path)&&File.Exists(untouched)&&E.Logs.First().Event=="已清理旧版本",
   "Apply retention only to explicitly selected historical package");
  verify(!E.Db.Read("files",new List<Entry>()).Any(f=>f.Path==old.Path),"Cleanup persisted");
  File.Delete(path);File.Delete(untouched);File.WriteAllBytes(old.Path,bytes);
  E.Files=original;E.Db.Save("files",original);
 }
 public async Task TestIndex(){
 var report=Path.Combine(AppContext.BaseDirectory,"index-tests.txt");
 File.WriteAllText(report,"");
 void CheckCase(bool b,string s){if(!b)throw new Exception(s);File.AppendAllText(report,s+"\n");}
 var r=new Repo{Id="demo/demo",Name="Demo",Custom=Path.Combine(Home,"Shared"),ByPlatform=false};
 C.Repos.Add(r);Directory.CreateDirectory(r.Custom);
 string first=Path.Combine(r.Custom,"Demo.apk"),number=Path.Combine(r.Custom,"Demo (2).apk"),other=Path.Combine(r.Custom,"different.apk");
 byte[] bytes=Encoding.UTF8.GetBytes("ReleaseDesk test "+Guid.NewGuid());
 var hash=Convert.ToHexString(SHA256.HashData(bytes));
 var a=new Asset(1,"Demo.apk",bytes.Length,"today","sha256:"+hash.ToLowerInvariant(),"");
 var l=new Release(1,"v1","","",new[]{a});var p=new Pick("Android",a);
 File.WriteAllBytes(first,bytes);File.WriteAllBytes(number,bytes);File.WriteAllBytes(other,new byte[bytes.Length]);
 await E.Run(C.Repos,true,false,l);
 CheckCase(E.Jobs.Count==0&&E.Files.Single().Path==first,"Fresh DB: skipped without downloading, preferred original");
 CheckCase(E.Db.Read("files",new List<Entry>()).Single().External,"Recovered file protected");
 await E.Clean(r,"v2",new[]{"Android"});CheckCase(File.Exists(first),"Auto-retention preserved scanned file");
 await TestHistoricalRetention(r,l,E.Files.Single(),CheckCase);
 C.Rename=true;
 await E.Run(C.Repos,true,false,l);
 CheckCase(E.Jobs.Count==0&&E.Files.Count==1,"Rename setting does not cause duplicates");
 var copies=await E.Duplicates(_=>{},default);
 CheckCase(copies.Count==1&&copies[0].Keep==first&&copies[0].Copy==number,"Only exact duplicates selected");
 var duplicate=copies.Single();
 File.AppendAllText(number,"edited");
 try{await E.Recycle(duplicate,_=>throw new Exception("Unsafe removal"));throw new Exception("No change detected");}catch(IOException){}
 CheckCase(File.Exists(number),"Revalidated before cleanup");
 File.WriteAllBytes(number,bytes);
 E.Files.Clear();E.Files.Add(new(r.Id,"Android","v1",Key(l,a),number,hash));
 await E.Recycle(duplicate,ShellBin.Send);
 CheckCase(File.Exists(first)&&!File.Exists(number)&&File.Exists(other)&&E.Db.Read("files",new List<Entry>()).Single().Path==first,"Windows recycle and SQLite remap");
 var historical=Path.Combine(C.Base,"Android",r.Name);
 Directory.CreateDirectory(historical);
 var extra=Path.Combine(historical,"old-name.apk");File.Copy(first,extra);
 var unrelated=Path.Combine(historical,"personal.apk");File.WriteAllBytes(unrelated,new byte[bytes.Length]);
 var cross=(await E.Duplicates(_=>{},default)).Single();
 CheckCase(cross.Keep==first&&cross.Copy==extra&&cross.CrossRepo==r.Id,"Cross-directory match by SHA-256, keep custom");
 File.AppendAllText(extra,"changed");
 try{await E.Recycle(cross,_=>throw new Exception("Unsafe cleanup"));throw new Exception("Changed copy accepted");}catch(IOException){}
 File.WriteAllBytes(extra,bytes);
 var custom=r.Custom;r.Custom="";
 try{await E.Recycle(cross,_=>throw new Exception("Unsafe cleanup"));throw new Exception("Stale rule accepted");}catch(IOException){}
 r.Custom=custom;
 await E.Recycle(cross,ShellBin.Send);
 CheckCase(File.Exists(first)&&File.Exists(unrelated)&&!File.Exists(extra)&&E.Files.Single().Path==first,"Re-check changes, recycle only historical copy");
 var renamed=Path.Combine(r.Custom,"renamed.apk");File.Move(first,renamed);
 var summary=await E.ScanLocal(_=>{},default,_=>Task.FromResult(l));
 CheckCase(E.State[r.Id]=="已是最新"&&E.Files.Single().Path==renamed,summary);
 var plain=a with {digest=null};var pp=new Pick("Android",plain);
 E.Files.Clear();CheckCase(!await E.Current(r,l,pp),"Size alone never trusted");
 CheckCase(await E.Current(r,l,pp,hash),"Verified post-download duplicate reused");
 CheckCase(await E.Current(r,l,pp),"History fallback without GitHub digest");
 var moved=Path.Combine(Home,"new");Directory.Move(r.Custom,moved);r.Custom=moved;
 CheckCase(await E.Current(r,l,pp)&&E.Files.Single().Path==Path.Combine(moved,"renamed.apk"),"Changed root and moved file");
 File.WriteAllBytes(Path.Combine(moved,"renamed.apk"),new byte[bytes.Length]);
 CheckCase(!await E.Current(r,l,p),"Damaged file not accepted");
 Page(0);Page(3);
 }
}

partial class Desk {
 public async Task TestApi(){
 var report=Path.Combine(AppContext.BaseDirectory,"api-tests.txt");
 File.WriteAllText(report,"");
 void CheckCase(bool b,string s){if(!b)throw new Exception(s);File.AppendAllText(report,s+"\n");}
 var now=DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
 E.Clock=()=>now;
 int calls=0;
 var r=new Repo{Id="offline/test",Name="Local"};
 var other=new Repo{Id="offline/other",Name="Second"};
 C.Repos.Add(r);C.Repos.Add(other);
 var content=Encoding.UTF8.GetBytes("sample");var hash=Convert.ToHexString(SHA256.HashData(content));
 var a=new Asset(100,"demo.apk",content.Length,"today","sha256:"+hash,"");
 var l=new Release(50,"v5","","",new[]{a});var p=new Pick("Android",a);
 var target=E.Target(r,l,p);Directory.CreateDirectory(Path.GetDirectoryName(target));File.WriteAllBytes(target,content);
 E.Files.Add(new(r.Id,p.Platform,l.tag_name,Key(l,a),target,hash));
 E.Refresh=Tick;
 HttpResponseMessage Response(int status,string body,int remaining){
 calls++;
 var result=new HttpResponseMessage((HttpStatusCode)status){Content=new StringContent(body)};
 result.Headers.Add("X-RateLimit-Limit","60");result.Headers.Add("X-RateLimit-Remaining",remaining.ToString());
 result.Headers.Add("X-RateLimit-Reset",now.AddMinutes(30).ToUnixTimeSeconds().ToString());result.Headers.ETag=new("\"e1\"");
 return result;
 }
 E.TestRequest=(_,_)=>Task.FromResult(Response(200,Serialize(l),59));
 var offline=await E.ScanLocal(_=>{},default,offline:true);
 CheckCase(calls==0&&offline.Contains("校验通过 1")&&E.State[r.Id]=="本地已核对","No cache, offline, zero HTTP: "+offline);
 await E.Fetch(r);await E.Fetch(r);
 CheckCase(calls==1&&E.Cached.Contains(r.Id)&&E.QuotaText.Contains("59 / 60")&&E.QuotaText.Contains("00:30:00"),"Fresh cache + countdown "+E.QuotaText);
 now=now.AddMinutes(11);
 E.TestRequest=(req,_)=>{CheckCase(req.Headers.IfNoneMatch.Any(),"ETag present");return Task.FromResult(Response(304,"",58));};
 CheckCase((await E.Fetch(r)).id==50&&calls==2,"304 refresh");
 E.TestRequest=(_,_)=>Task.FromResult(Response(403,"API rate limit exceeded",0));
 await E.Run(C.Repos,true,fresh:true);
 CheckCase(calls==3&&E.Paused&&E.State.Values.All(x=>x=="API 限流")&&E.Jobs.Count==0,"403: one call, no retries or requests to next repo");
 now=now.AddSeconds(3);CheckCase(E.QuotaText.Contains("00:29:57"),E.QuotaText);
 var summary=await E.ScanLocal(_=>{},default);
 CheckCase(calls==3&&summary.Contains("校验通过 1")&&summary.Contains("限流影响 2"),"Limited: "+summary);
 var reload=new Engine();reload.Clock=()=>now;
 CheckCase(reload.Paused&&reload.Snapshot(r).Value.id==50,"Persistent cache + limit");reload.Db.Dispose();
 now=now.AddMinutes(30);
 E.TestRequest=(_,_)=>Task.FromResult(Response(200,Serialize(l),0));
 await E.Fetch(r);CheckCase(E.Paused&&calls==4,"Resume after reset, stop on final successful response");
 now=now.AddMinutes(31);
 E.TestRequest=(_,_)=>{calls++;throw new HttpRequestException("Network unreachable");};
 string net=await E.ScanLocal(_=>{},default);
 CheckCase(E.State[r.Id]=="网络异常"&&net.Contains("使用缓存 1")&&net.Contains("校验通过 1"),"Network fallback "+net);
 E.TestRequest=(_,_)=>Task.FromResult(Response(200,Serialize(l with {assets=Array.Empty<Asset>()}),52));
 await E.Run(new[]{r},true);CheckCase(E.State[r.Id]=="未匹配安装包","Empty match classified");
 E.TestRequest=(_,_)=>{var msg=Response(429,"secondary rate limit",50);msg.Headers.RetryAfter=new(TimeSpan.FromSeconds(90));return Task.FromResult(msg);};
 await E.Run(C.Repos,true,fresh:true);
 CheckCase(E.Paused&&E.QuotaText.Contains("00:01:30"),"429 retry-after");
 Page(0);Tick();UpdateLayout();
 CheckCase(!footer.Text.Contains("API")&&!footer.Text.Contains("倒计时"),"No quota on sidebar");
 var primary=actions.Children.OfType<Button>().Single(b=>b.Foreground==Brushes.White);
 var entry=Input("unsaved");body.Children.Add(entry);
 foreach(bool dark in new[]{true,false}){
 SyncTheme(dark);UpdateLayout();
 CheckCase(Background==Bg&&Foreground==TextColor&&title.Foreground==TextColor&&title.IsVisible&&title.Text.Length>0&&Bg.Color.A==255,"Theme keeps window background and page title");
 CheckCase(entry.Text=="unsaved"&&body.Children.Contains(entry)&&appliedDark==dark,"Switch without resetting fields");
 CheckCase(primary.Foreground==Brushes.White&&primary.Template==ButtonSkin&&primary.Template.FindName("shade",primary) is Border,"High contrast primary template");
 CheckCase(ButtonSkin.Triggers.OfType<Trigger>().Single(t=>t.Property==UIElement.IsMouseOverProperty).Setters.Cast<Setter>().All(s=>s.TargetName=="shade"&&s.Property==Border.BackgroundProperty),"Hover changes background layer only");
 }
 C.FollowSystem=true;CheckCase(Clone(C).FollowSystem&&C.EffectiveDark==Config.SystemDark(),"Follow Windows app color");
 C.FollowSystem=false;body.Children.Remove(entry);UpdateLayout();
 var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
 bmp.Render(this);var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));using var output=File.Create(Path.Combine(AppContext.BaseDirectory,"limit.png"));enc.Save(output);
 }
}
partial class Desk {
 public async Task TestPortable(){
 var report=Path.Combine(AppContext.BaseDirectory,"portable-tests.txt");File.WriteAllText(report,"");
 void Verify(bool b,string text){if(!b)throw new Exception(text);File.AppendAllText(report,text+"\n");}
 var initialHome=Home;
 var origin=DevicePaths.Here();
 Verify(origin.Resolve(@".\Apps")==Path.Combine(Home,"Apps")&&origin.Resolve("%DOWNLOADS%")==origin.Downloads,"Relative + known Downloads");
 var example=origin with {App=@"X:\old\ReleaseDesk",Downloads=@"X:\Users\A\Downloads",Profile=@"X:\Users\A",Desktop=@"X:\Users\A\Desktop",Documents=@"X:\Users\A\Documents"};
 var simulated=new Config{Root=@"Y:\Apps",Repos=new(){new Repo{Name="r",Id="test/r",Custom=@"X:\Users\A\Downloads"}}};
 simulated.AdaptPaths(example,true);
 Verify(simulated.Base==Path.Combine(Home,"Downloads")&&simulated.Location(simulated.Repos[0])==origin.Downloads,"Foreign drive + username remap");
 try{origin.Resolve(@"..\outside");throw new Exception("relative escape");}catch(ArgumentException){}
 var r=new Repo{Id="demo/app",Name="Demo"};C.Repos.Add(r);C.Root=@".\Packages";C.Times="09:20,18:05";
 E.Token="mock-token-"+Guid.NewGuid();var token=E.Token;
 E.Log("test","history");E.State[r.Id]="已是最新";
 var folder=C.PackageDir(r,"v1","Android");Directory.CreateDirectory(folder);
 foreach(var name in new[]{"demo.apk","other.apk"}){
 var path=Path.Combine(folder,name);await File.WriteAllTextAsync(path,name);
 E.Files.Add(new(r.Id,"Android","v1",name,path,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))));
 }
 File.WriteAllText(Path.Combine(folder,"personal.apk"),"unrelated");
 E.Db.CommitMove(C,E.Files);
 var secret=Guid.NewGuid().ToString("N");
 var zip=Path.Combine(Home,"Backup","move.zip");
 var basic=Path.Combine(Home,"Backup","basic.zip");
 await E.ExportBundle(zip,true,secret,_=>{},default);
 await E.ExportBundle(basic,false,null,_=>{},default);
 Verify(E.Inspect(basic).Source.Payload.Count==0&&!E.Inspect(basic).Source.TokenIncluded,"Metadata-only opt-out");
 using(var z=System.IO.Compression.ZipFile.OpenRead(zip)){
 Verify(z.Entries.Count==4&&z.Entries.All(item=>{using var sr=new StreamReader(item.Open());return !sr.ReadToEnd().Contains(token);}),"Only two indexed packages, no plaintext token");
 }
 Home=Path.Combine(initialHome,"SecondPC");
 var other=new Engine();using var store=other.Db;other.Token="previous";
 var plan=other.Inspect(zip);var dest=plan.Target.PackageDir(plan.Target.Repos[0],"v1","Android");
 Verify(dest==Path.Combine(Home,"Packages","Android","Demo"),"Restore follows new program root");
 try{await other.RestoreBundle(plan,"wrong",_=>{},default);throw new Exception("wrong password accepted");}catch(InvalidDataException){}
 Verify(other.Token=="previous"&&!Directory.Exists(dest)&&other.Files.Count==0,"Wrong password leaves data unchanged");
 var damaged=Path.Combine(Home,"damaged.zip");File.Copy(zip,damaged);
 using(var z=System.IO.Compression.ZipFile.Open(damaged,System.IO.Compression.ZipArchiveMode.Update)){
 var item=z.GetEntry("packages/1");using var s=item.Open();s.WriteByte(42);}
 try{await other.RestoreBundle(other.Inspect(damaged),secret,_=>{},default);throw new Exception("damage accepted");}catch(InvalidDataException){}
 Verify(!File.Exists(Path.Combine(dest,"demo.apk"))&&other.Token=="previous","Corrupted payload rollback");
 Directory.CreateDirectory(dest);var first=Path.Combine(dest,"demo.apk");File.WriteAllText(first,"user");
 await other.RestoreBundle(plan,secret,_=>{},default);
 Verify(File.ReadAllText(first)=="user"&&other.Files.All(f=>File.Exists(f.Path))&&other.Files.Count==2,"File collision preserved");
 Verify(other.Token==token&&other.C.Times==C.Times&&other.Logs.Count==1&&other.State[r.Id]=="已是最新","Token re-protected + settings, logs, state restored");
 Verify(Directory.GetFiles(other.BackupDir,"*.db").Length>0,"Rollback database saved");
 await other.RestoreBundle(other.Inspect(zip),secret,_=>{},default);
 Verify(Directory.GetFiles(dest).Length==3,"Repeated restore creates no duplicates");
 var again=new Engine();using var check=again.Db;
 Verify(again.Token==token&&again.Files.Count==2&&again.C.Repos.Count==1,"Restart persistence");
 Home=initialHome;TestMigrationWindows(zip,basic,secret,Verify);Page(3);UpdateLayout();
 var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
 bmp.Render(this);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
 using var output=File.Create(Path.Combine(AppContext.BaseDirectory,"portable.png"));encoder.Save(output);
 }
}
partial class Desk {
 // Exercise the actual WPF controls. Only the file picker, confirmation and result message are substituted.
 static IEnumerable<T> MigrationControls<T>(DependencyObject parent) where T:DependencyObject {
 foreach(var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>()){
 if(child is T found)yield return found;
 foreach(var nested in MigrationControls<T>(child))yield return nested;
 }
 }
 void TestMigrationWindows(string encrypted,string basic,string pass,Action<bool,string> verify){
 var export=MigrationWindow(false,Path.Combine(Home,"test-interface.zip"),_=>false,_=>{});
 export.Show();
 try{
 var toggle=MigrationControls<CheckBox>(export).First(x=>x.Content?.ToString()=="加密带走 GitHub Token");
 toggle.IsChecked=true;
 verify(MigrationControls<PasswordBox>(export).Count()==2,"Separate creation password and confirmation fields");
 }finally{export.Close();}
 var simple=MigrationWindow(true,basic,_=>false,_=>{});
 simple.Show();
 try{verify(!MigrationControls<PasswordBox>(simple).Any(),"Plain backup: no password required");}finally{simple.Close();}
 var confirmations=0;string result=null;Exception failed=null;
 var w=MigrationWindow(true,encrypted,_=>{confirmations++;return true;},message=>result=message);
 w.ContentRendered+=async(_,_)=>{
 try{
 var controls=MigrationControls<CheckBox>(w).ToList();
 controls.Single(x=>x.Content.ToString().StartsWith("同步此电脑")).IsChecked=false;
 var mask=MigrationControls<PasswordBox>(w).Single();
 var reveal=controls.Single(x=>x.Content.ToString()=="显示密码");
 var button=MigrationControls<Button>(w).Single(x=>x.Content.ToString()=="确认恢复");
 async Task Submit(){
 button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 for(int i=0;i<600&&!button.IsEnabled;i++)await Task.Delay(50);
 if(!button.IsEnabled)throw new TimeoutException("Restore button did not complete");
 }
 await Submit();
 verify(confirmations==0&&w.IsVisible,"Empty password blocked");
 mask.Password="wrong";await Submit();
 verify(w.IsVisible&&mask.Password.Length==0&&MigrationControls<TextBlock>(w).Any(t=>t.Text.Contains("请重新输入创建备份时")),"Wrong password: feedback and retry");
 mask.Password=pass;reveal.IsChecked=true;
 var plain=MigrationControls<TextBox>(w).Single();
 verify(plain.Text==pass&&mask.Visibility==Visibility.Collapsed,"Reveal");
 plain.Text=pass+"x";reveal.IsChecked=false;
 verify(mask.Password==pass+"x"&&plain.Text==""&&plain.Visibility==Visibility.Collapsed,"Hide and clear visible text");
 mask.Password=pass;
 await Submit();if(w.IsVisible)throw new Exception("Restore did not close the dialog");
 }catch(Exception ex){failed=ex;if(w.IsVisible)w.Close();}
 };
 w.ShowDialog();
 if(failed!=null)throw failed;
 verify(confirmations==2&&result!=null&&E.Files.Count==2&&E.Token.StartsWith("mock-token-"),"Modal restore succeeded, Token and package records restored");
 }
}
