partial class Desk {
 void PortableDialog(bool restore){
 if(!CanEdit())return;
 var password=new PasswordBox{MinHeight=34,Margin=new(3)};
 var repeat=new PasswordBox{MinHeight=34,Margin=new(3)};
 var include=Check("打包已校验的安装包",false);
 var secret=Check(E.HasToken?"加密带走 GitHub Token":"当前没有可导出的 Token",false);
 secret.IsEnabled=E.HasToken;
 var fields=Stack(Field("迁移密码 · 至少 10 个字符",password),Field("再次输入",repeat));
 fields.Visibility=Visibility.Collapsed;
 secret.Click+=(_,_)=>fields.Visibility=secret.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
 var description=Stack();var list=Stack();var buttons=Row();
 var progress=T("",13,Blue);var sync=Check("同步此电脑的定时任务和登录启动设置",true);
 var w=Dialog(restore?"从迁移包恢复":"创建迁移包",list,buttons);
 RestorePlan plan=null;
 string file;
 if(restore){
 var open=new Microsoft.Win32.OpenFileDialog{Title="选择可信的 ReleaseDesk 迁移包",Filter="ReleaseDesk 迁移包|*.zip"};
 if(open.ShowDialog(this)!=true)return;
 file=open.FileName;plan=E.Inspect(file);var doc=plan.Source;
 description.Children.Add(T($"备份于 {doc.Created.ToLocalTime():yyyy-MM-dd HH:mm}     ·     {doc.Settings.Repos.Count} 个仓库",17,TextColor,true));
 description.Children.Add(T($"{doc.Files.Count} 条下载记录    {doc.Logs.Count} 条日志    {doc.Payload.Count} 个安装包（{Size(doc.Payload.Values.Sum())}）",13,Muted));
 description.Children.Add(T("请只恢复你信任的迁移包。恢复会替换当前设置、仓库列表、下载记录和历史日志。原数据库将自动备份。",13,Muted));
 if(doc.TokenIncluded)description.Children.Add(Field("迁移密码 · 验证后替换本机 Token",password));
 else description.Children.Add(T("备份不含 Token，保留本机凭据。",13,Blue));
 list.Children.Add(Box(description));
 var dirs=Stack(T("恢复后的下载位置",16,TextColor,true),T("全局    "+plan.Target.Base));
 foreach(var r in plan.Target.Repos.Where(x=>x.Custom!=""))dirs.Children.Add(T(r.Name+"    "+plan.Target.Location(r),13,Muted));
 dirs.Children.Add(T("已根据当前程序位置和系统下载目录适配。同名异内容的安装包将另存。",12,Muted));
 if(plan.Target.UpdateRepo!="")dirs.Children.Add(T("应用更新来源    "+plan.Target.UpdateRepo,13,Blue));
 if(plan.Target.Proxy!="")dirs.Children.Add(T("网络代理    "+plan.Target.Proxy,13,Blue));
 dirs.Children.Add(sync);list.Children.Add(Box(dirs));
 }else{
 Directory.CreateDirectory(E.BackupDir);
 var save=new Microsoft.Win32.SaveFileDialog{Title="保存到新文件",InitialDirectory=E.BackupDir,FileName=$"ReleaseDesk-{DateTime.Now:yyyyMMdd-HHmmss}.zip",Filter="ReleaseDesk 迁移包|*.zip",OverwritePrompt=false};
 if(save.ShowDialog(this)!=true)return;
 file=save.FileName;
 list.Children.Add(Box(Stack(T("备份已保存的数据",17,TextColor,true),T($"{C.Repos.Count} 个仓库   ·   {E.Files.Count} 条下载记录   ·   {E.Logs.Count} 条日志",14),T(file,12,Muted))));
 list.Children.Add(Box(Stack(include,T("只复制当前各仓库目录下与记录哈希一致的文件，不会打包整个下载目录。",13,Muted),
 secret,fields,T("只有 Token 会加密，配置、日志及安装包在 ZIP 内可直接读取。请妥善保管迁移包，密码遗失后无法解密。",13,Muted))));
 }
 list.Children.Add(progress);
 using var cancel=new CancellationTokenSource();bool running=false;
 w.Closing+=(_,a)=>{if(running){a.Cancel=true;cancel.Cancel();}};
 buttons.Children.Add(B("取消",w.Close));
 buttons.Children.Add(Btn(restore?"确认恢复":"创建备份",async()=>{
 if(!CanEdit())return;
 if(!restore&&secret.IsChecked==true&&(password.Password.Length<10||password.Password!=repeat.Password))throw new Exception("密码需至少 10 个字符且两次输入一致");
 if(restore&&MessageBox.Show(w,"确定用此迁移包替换本机配置和历史记录？","确认迁移",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
 running=true;list.IsEnabled=false;
 try{
 void Report(string message)=>progress.Text=message;
 string result=restore?await E.RestoreBundle(plan,password.Password,Report,cancel.Token):await E.ExportBundle(file,include.IsChecked==true,secret.IsChecked==true?password.Password:null,Report,cancel.Token);
 if(restore){
 if(sync.IsChecked==true){
 try{SystemTasks.Register(C);E.Db.Save("registered",true);result+="\n系统任务已同步。";}
 catch(Exception ex){result+="\n系统任务未同步，请重新保存设置。"+ex.Message;}
 }else result+="\n未修改本机已有系统任务。请保存设置以同步。";
 }
 running=false;w.Close();if(restore)Theme();MessageBox.Show(this,result,"ReleaseDesk");
 }catch(OperationCanceledException){running=false;w.Close();}
 finally{running=false;list.IsEnabled=true;password.Clear();repeat.Clear();}
 },true));w.ShowDialog();
 }
}

