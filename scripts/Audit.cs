// Compiled only in an isolated copy of src. No audit entry point in the public application.
partial class Store {
 internal void LoadSnapshot(string file){
  using var source=new SqliteConnection(new SqliteConnectionStringBuilder{
   DataSource=file,Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString());
  source.Open();
  db.Dispose();
  db=new SqliteConnection("Data Source=:memory:;Pooling=False");
  db.Open();
  source.BackupDatabase(db);
 }
}
partial class Engine {
 internal void LoadSnapshot(string file){
  Db.LoadSnapshot(file);
  C=Db.Read<Config>("config",null)??throw new InvalidDataException("Missing configuration");
  Files=Db.Read("files",new List<Entry>());
  InitApi();
 }
}

static class MaintenanceAudit {
 static async Task<int> Main(string[] args){
  Console.OutputEncoding=Encoding.UTF8;
  try{
   // The normal constructor writes device information. Only allow it to see a new sandbox.
   Home=Path.GetFullPath(args[0]);
   if(Directory.Exists(Home))throw new InvalidOperationException();
   var e=new Engine();
   using var store=e.Db;
   Home=Path.TrimEndingDirectorySeparator(Path.GetFullPath(args[1]))+Path.DirectorySeparatorChar;
   e.LoadSnapshot(Path.Combine(Data,"desk.db"));
   int rounds=int.Parse(args[2]);
   bool verbose=args.Contains("--details");
   if(e.TokenUnavailable){
    Console.Error.WriteLine("不能用当前账户解密已保存的凭据，请在原 Windows 用户下核对。");
    return 4;
   }
   var copies=await e.Duplicates(_=>{},default);
   var cross=copies.Count(x=>x.CrossRepo!=null);
   Console.WriteLine($"仓库 {e.C.Repos.Count}，已登记 {e.Files.Count}，同目录重复 {copies.Count-cross}，跨目录重复 {cross}");
   if(verbose)foreach(var row in copies)Console.WriteLine($"重复候选 {row.Keep} | {row.Copy}");
   int pending=0, unknown=0;
   for(int i=0;i<=rounds;i++){
    int verified=0, total=0, missing=0, updates=0, disabled=0;
    foreach(var r in e.C.Repos){
     try{
      using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(45));
      var l=i==0?e.Snapshot(r)?.Value:await e.Fetch(r,ct:timeout.Token,fresh:true);
      if(l==null){missing++;if(verbose)Console.WriteLine($"{r.Name} 无缓存");continue;}
      var picks=Match(r,l);
      if(picks.Count==0){missing++;if(verbose)Console.WriteLine($"{r.Name} 未匹配");continue;}
      foreach(var p in picks){
       total++;
       if(await e.Current(r,l,p,inspectOnly:true)){verified++;continue;}
       if(r.Enabled)updates++;else disabled++;
       if(verbose)Console.WriteLine($"未命中 {r.Name} {p.Platform} {l.tag_name} {p.File.name}");
      }
     }catch(Exception ex){
      missing++;if(verbose)Console.WriteLine($"{r.Name} {Engine.Failure(ex)}");
     }
    }
    Console.WriteLine($"{(i==0?"缓存":"联网 "+i)}  命中 {verified}/{total}，启用项待下载 {updates}，停用项未命中 {disabled}，未判定仓库 {missing}");
    if(i==0 && rounds>0)continue;
    pending+=updates;unknown+=missing;
   }
   if(unknown!=0)return 4;
   if(copies.Count!=0)return 3;
   return pending==0?0:2;
  }catch(Exception error){
   Console.Error.WriteLine("核对未完成 "+error.GetType().Name);
   return 1;
  }
 }
}
