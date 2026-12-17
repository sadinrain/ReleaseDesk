partial class Desk {
 async Task TestLayouts(Action<bool,string> expect){
 C.Layout=1;C.Root=Path.Combine(Home,"Layout cases");C.Repos.Clear();E.Files.Clear();
 var first=new Repo{Id="demo/one",Name="One"};
 var second=new Repo{Id="demo/two",Name="Two"};
 var custom=new Repo{Id="demo/local",Name="独立",Custom=Path.Combine(Home,"fixed"),ByPlatform=false};
 C.Repos.AddRange(new[]{first,second,custom});
 Release Seed(Repo r,string content){
 var bytes=Encoding.UTF8.GetBytes(content);
 var hash=Convert.ToHexString(SHA256.HashData(bytes));
 var a=new Asset(1,"Demo.apk",bytes.Length,"today","sha256:"+hash,"");
 var l=new Release(1,"v1","","",new[]{a});
 var path=E.Target(r,l,new Pick("Android",a));
 Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllBytes(path,bytes);
 E.Files.Add(new(r.Id,"Android","v1",Key(l,a),path,hash,true));
 return l;
 }
 var a=Seed(first,"alpha");var b=Seed(second,"beta");Seed(custom,"local");
 E.Db.CommitMove(C,E.Files);
 string personal=Path.Combine(C.Base,"One","Android","mine.txt");File.WriteAllText(personal,"mine");
 var next=Clone(C);next.Layout=3;
 var plan=await E.PlanLayout(next);
 expect(plan.Count==2&&!File.Exists(plan[0].Target)&&E.Files.All(x=>File.Exists(x.Path)),"Preview only; custom untouched");
 Directory.CreateDirectory(Path.GetDirectoryName(plan[1].Target));
 File.WriteAllText(plan[1].Target,"user");
 try{await E.ApplyLayout(next,plan);throw new Exception("Conflict accepted");}catch(IOException){}
 expect(C.Layout==1&&E.Db.Read<Config>("config",null).Layout==1&&!File.Exists(plan[0].Target)&&E.Files.All(x=>File.Exists(x.Path)),"Rollback after partial copy");
 await E.ApplyLayout(next,await E.PlanLayout(next));
 expect(File.ReadAllText(personal)=="mine"&&File.ReadAllText(plan[1].Target)=="user"&&!Directory.Exists(Path.Combine(C.Base,"Two")),"Preserve personal files, clean empty folders");
 expect(E.Files[0].Path==Path.Combine(C.Base,"Android","One","Demo.apk")&&E.Files[2].Path==Path.Combine(custom.Custom,"Demo.apk"),"Platform layout and custom paths");
 next=Clone(C);next.Layout=4;
 var existing=Path.Combine(C.Base,"Android","existing.apk");
 File.Copy(E.Files[0].Path,existing);
 plan=await E.PlanLayout(next);
 expect(plan[0].Reuse&&plan[0].Target==existing,"Hash reuse");
 await E.ApplyLayout(next,plan);
 expect(Directory.GetFiles(Path.Combine(C.Base,"Android")).Length==2&&E.Db.Read<List<Entry>>("files",null).SequenceEqual(E.Files),"Flat platform and saved index");
 for(int i=0;i<2;i++){
 await E.Run(new[]{first},true,false,a);
 await E.Run(new[]{second},true,false,b);
 expect(E.Jobs.Count==0,"Repeated checks queue zero downloads");
 }
 next=Clone(C);next.Layout=1;
 await E.ApplyLayout(next,await E.PlanLayout(next));
 expect(C.Owns(first,E.Files[0])&&C.Owns(second,E.Files[1]),"Back to repository layout");
 Page(3);UpdateLayout();
 }
}
