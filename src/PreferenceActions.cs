partial class Engine {
 internal Dictionary<string,object> PreferenceData(Config cfg,string token,bool builtin){
  var data=new Dictionary<string,object>{{"config",cfg},{"registered",false}};
  if(token!=null)data["token"]=ProtectToken(token);
  if(builtin)data["ariaChoice"]=null;
  return data;
 }
 internal void AcceptPreferences(Config cfg,bool credentialsChanged){
  C=cfg;if(credentialsChanged)InitApi();
 }
}
partial class Desk {
 sealed partial class Prefs {
  internal void Reset(int tab){
   var initial=new Config{Layout=3};
   string[][] names={
    new[]{"Daily","Startup","Hidden","CatchUp","Auto","Notify","Dark","FollowSystem","Times"},
    new[]{"Layout","Root","Keep","Rename"},
    new[]{"UseAria","AutoFallback","Resume","AriaCheck","Connections","Splits","MinSplit","GlobalLimit","Limit","Parallel","Retry","Timeout"},
    new[]{"Proxy"},Array.Empty<string>(),new[]{"UpdateRepo","PublicKey"}
   };
   ready=false;
   for(int i=0;i<Names.Length;i++){
    if(tab>=0&&i!=tab)continue;
    foreach(var key in names[i]){
     var property=typeof(Config).GetProperty(key);property.SetValue(Draft,property.GetValue(initial));
    }
    if(i==2)defaultEngine=E.Db.Read<EngineChoice>("ariaChoice",null)!=null;
    if(i==3)tokenChange=null;
    Build(i);
   }
   ready=true;d.SyncTheme(Draft.EffectiveDark);Select(Index);Changed();
  }
  void ConfirmReset(bool all){
   if(!d.CanEdit())return;
   string scope=all?"全部分类":Names[Index];
   if(MessageBox.Show(d,"恢复「"+scope+"」的默认值？\n保留仓库、独立目录、下载记录和已保存的 Token。保存前可以撤销。","恢复默认设置",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
    Reset(all?-1:Index);
  }
  bool ValidFields(int tab=-1){
   foreach(var item in errors){
    if(tab!=-1&&tab!=item.Value.Tab)continue;
    Jump(item.Key);return false;
   }
   return true;
  }
  internal async Task<bool> Commit(Action<Config> register=null){
   if(Saving||!d.CanEdit()||!ValidFields())return false;
   var next=Clone(Draft);SystemTasks.Check(next);
   if((next.UpdateRepo!=Saved.UpdateRepo||next.PublicKey!=Saved.PublicKey)&&next.UpdateRepo!=""&&
    (next.UpdateRepo!=Official.Repo||next.PublicKey!=Official.PublicKey)&&
    MessageBox.Show(d,"将使用自定义来源及公钥验证程序更新，请确认信任 "+next.UpdateRepo+"。","更改更新来源",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
   var changes=E.PreferenceData(next,tokenChange,defaultEngine);
   Saving=true;d.settingsTop.IsEnabled=d.body.IsEnabled=false;
   try{
    if(PathsChanged&&E.Files.Count>0){
     if(!await d.ReviewLayout(next,changes))return false;
    }else{
     Directory.CreateDirectory(next.Base);E.Db.Batch(changes);
    }
    E.AcceptPreferences(next,tokenChange!=null);
    try{if(register==null)SystemTasks.Register(next);else register(next);E.Db.Save("registered",true);}
    catch(Exception ex){MessageBox.Show(d,"设置已保存，系统任务同步失败。\n"+ex.Message,"ReleaseDesk");}
    d.Theme();return true;
   }finally{Saving=false;d.settingsTop.IsEnabled=d.body.IsEnabled=true;}
  }

  internal ComboBox proxyMode;
  StackPanel Network(){
   int kind=Draft.Proxy==""?0:Draft.Proxy=="direct"?1:2;
   var proxy=d.Input(kind==2?Draft.Proxy:"");proxy.Margin=new(0,7,0,0);
   var address=Validate(proxy,"代理地址",s=>{
    if(kind!=2){Draft.Proxy=kind==0?"":"direct";return null;}
    if(!Uri.TryCreate(s,UriKind.Absolute,out var u)||u.Scheme is not ("http" or "https" or "socks5")||u.UserInfo!=""||u.Host=="")
     return "请输入无密码的代理地址，例如 http://127.0.0.1:7890";
    Draft.Proxy=s;return null;
   });
   address.Visibility=Show(kind==2);
   proxyMode=Choice(kind,new[]{"跟随系统","直接连接","自定义代理"},i=>{
    kind=i;address.Visibility=Show(i==2);
    validate[proxy]();
   });
   var info=Label("",13,d.Muted);info.Margin=new(0,0,0,9);
   void Status(){
    info.Text=tokenChange!=null?(tokenChange==""?"保存后移除 Token":"保存后使用新 Token"):
     E.TokenUnavailable?"原电脑的 Token 无法解密，请重新配置。":E.HasToken?"已配置 · 使用当前 Windows 用户加密":"未配置 · 匿名查询";
    Changed();
   }
   Status();
   void ChangeToken(){
    var w=Modal("配置 GitHub Token",470);
    var entry=new PasswordBox{Margin=new(3,8,3,8),MinHeight=34};
    w.Content=Pad(d.Stack(d.T("仅用于 GitHub API 查询。保存设置后生效。",13,d.Muted),entry,
     d.Row(d.B("取消",w.Close),d.B("确定",()=>{
      var value=entry.Password.Trim();if(value.Length==0)throw new Exception("请输入 Token");
      tokenChange=value;Status();w.Close();
     },true))));
    w.ShowDialog();entry.Clear();
   }
   return d.Stack(Group("\uE774","网络连接",Card(
    Setting("代理模式","支持 HTTP、HTTPS 和 SOCKS5。后两种使用 HttpClient。",proxyMode,"代理地址 网络",address),
    Setting("连接诊断","使用当前代理选项和已保存的凭据。",d.Btn("测试网络",async()=>{
     if(!ValidFields(3))return;
     using var client=E.Client(Draft);await E.RefreshQuota(Draft);
     using var web=await client.GetAsync("https://github.com",HttpCompletionOption.ResponseHeadersRead);
     web.EnsureSuccessStatusCode();MessageBox.Show(d,"GitHub 和 API 连接正常。","连接诊断");
    }),"测试网络"))),
    Group("\uE8D7","GitHub 访问",Card(
     Setting("GitHub Token","仅用于查询发布信息。",
      d.Row(d.B("配置 Token",ChangeToken),d.B("移除 Token",()=>{
       if(MessageBox.Show(d,"保存后将使用匿名访问，是否继续？","移除 Token",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){
        tokenChange=E.HasToken||E.TokenUnavailable?"":null;Status();
       }
      })),"密钥 令牌 认证",info),
     Setting("API 额度","查看剩余额度与重置时间。",d.Btn("刷新额度",async()=>{
      if(!ValidFields(3))return;
      await E.RefreshQuota(Draft);MessageBox.Show(d,E.QuotaText,"GitHub API");
     }),"倒计时 限流"))));
  }

  void Import(){
   if(!d.CanEdit())return;
   var picker=new Microsoft.Win32.OpenFileDialog{Filter="配置|*.json"};
   if(picker.ShowDialog(d)!=true)return;
   var config=JsonSerializer.Deserialize<Config>(File.ReadAllText(picker.FileName))??throw new Exception("配置为空");
   config.UpdateRepo=Saved.UpdateRepo;config.PublicKey=Saved.PublicKey;SystemTasks.Check(config);
   if(MessageBox.Show(d,$"以导入内容替换待保存的设置和仓库列表？\n共 {config.Repos.Count} 个仓库\n下载目录  {config.Base}\n保存设置后生效。","导入配置",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   ready=false;Draft=config;tokenChange=null;defaultEngine=false;
   for(int i=0;i<Names.Length;i++)Build(i);
   ready=true;d.SyncTheme(Draft.EffectiveDark);Select(1);Changed();
  }
  void Export(){
   if(!ValidFields())return;
   var c=Clone(Draft);SystemTasks.Check(c);
   var picker=new Microsoft.Win32.SaveFileDialog{FileName="ReleaseDesk.json",Filter="配置|*.json"};
   if(picker.ShowDialog(d)==true){c.PublicKey=c.UpdateRepo="";File.WriteAllText(picker.FileName,Serialize(c));}
  }
  StackPanel Backup()=>d.Stack(
   Group("\uE8AB","更换电脑",Card(
    Setting("打包迁移","包含已保存的设置、仓库、下载记录和日志，可选安装包与加密 Token。",d.B("创建迁移包",()=>d.PortableDialog(false)),"创建迁移包 备份"),
    Setting("恢复数据","恢复前可预览目标目录和文件冲突。",d.B("从迁移包恢复",()=>{
     if(Dirty){MessageBox.Show(d,"请先保存或撤销修改，再恢复迁移包。");return;}d.PortableDialog(true);
    }),"从迁移包恢复 导入"))),
   Group("\uE8A5","仅复制配置",Card(
    Setting("JSON 配置","包含设置和仓库列表，不含 Token、下载记录及程序更新源。",d.Row(d.B("导入配置",Import),d.B("导出配置",Export)),"导入配置 导出配置"))));
  StackPanel Update(){
   var repo=d.Input(Draft.UpdateRepo);var key=d.Input(Draft.PublicKey,6);
   repo.Margin=key.Margin=new(0,4,0,0);
   var pub=Validate(key,"RSA 公钥",s=>{
    Draft.PublicKey=s;
    if(Draft.UpdateRepo=="")return null;
    try{using var rsa=RSA.Create();rsa.ImportFromPem(s);if(!s.Contains("PRIVATE KEY"))return null;}catch{}
    return "请输入有效的 RSA 公钥（PEM 格式）";
   });
   var source=Validate(repo,"更新仓库",s=>{
    Draft.UpdateRepo=s;
    validate[key]();
    return s==""||Valid(s)?null:"请填写 owner/repo 或留空";
   });
   var current=Label("",13,d.Muted);current.Margin=new(0,0,0,10);
   void Display()=>current.Text=Draft.UpdateRepo==""?"已关闭程序更新":Draft.UpdateRepo;
   repo.TextChanged+=(_,_)=>Display();Display();
   return d.Stack(
    Group("\uE895","程序版本",Card(Setting("ReleaseDesk "+Official.Label,"Windows x64 · 绿色版，使用已保存的配置检查。",d.Btn("检查应用更新",async()=>MessageBox.Show(d,await d.Upgrade(),"应用更新")),"检查更新 版本"))),
    Group("\uE713","更新来源",Card(
     Setting("当前仓库","只使用可信来源和签名公钥。",d.B("恢复官方来源",()=>{repo.Text=Official.Repo;key.Text=Official.PublicKey;}),"官方更新源",current),
     More("高级设置 · 自定义更新来源",
      Setting("更新仓库","留空可关闭应用更新。",new Border(),"owner/repo",source),
      Setting("RSA 公钥","PEM 格式",new Border(),"签名 验签",pub)))));
  }
 }
}
