partial class Desk {
 sealed class MigrationPassword {
 readonly PasswordBox masked=new(){MinHeight=34,Margin=new(3)};
 readonly TextBox plain=new(){MinHeight=34,Margin=new(3),Visibility=Visibility.Collapsed,IsUndoEnabled=false};
 readonly CheckBox reveal;
 public StackPanel View {get;}
 public string Value=>reveal.IsChecked==true?plain.Text:masked.Password;
 public MigrationPassword(Desk desk,string label){
 reveal=desk.Check("显示密码",false);
 View=desk.Stack(desk.Split(desk.T(label,13,desk.Muted),reveal),masked,plain);
 reveal.Checked+=(_,_)=>{
 plain.Text=masked.Password;masked.Clear();masked.Visibility=Visibility.Collapsed;
 plain.Visibility=Visibility.Visible;plain.Focus();plain.CaretIndex=plain.Text.Length;
 };
 reveal.Unchecked+=(_,_)=>{
 masked.Password=plain.Text;plain.Clear();plain.Visibility=Visibility.Collapsed;
 masked.Visibility=Visibility.Visible;
 };
 }
 public void Hide()=>reveal.IsChecked=false;
 public void Clear(){Hide();masked.Clear();plain.Clear();}
 }
 static string MigrationError(Exception ex,bool restore){
 var prefix=restore?"恢复失败。":"备份失败。";
 return prefix+(ex switch{
 InvalidDataException when ex.Message.Contains("迁移密码")=>"请重新输入创建备份时的迁移密码（不是 GitHub Token）。若密码正确，请检查迁移包是否完整。",
 InvalidDataException when ex.Message.Contains("安装包")=>"安装包未通过校验。请重新复制原始 ZIP 或重新创建备份。",
 InvalidDataException or JsonException or FormatException=>"请选择 ReleaseDesk 创建的完整迁移包 ZIP，不能使用软件发行包或普通 JSON 配置。",
 FileNotFoundException or DirectoryNotFoundException=>"找不到文件或目录，请检查文件位置和移动磁盘连接。",
 UnauthorizedAccessException=>"没有读写权限，请检查目标目录权限。",
 SqliteException=>"无法写入数据库。请检查可用空间和程序目录权限。",
 IOException=>"请检查剩余磁盘空间、目录位置和文件占用情况。\n"+ex.Message,
 _=>ex.Message
 });
 }
 void PortableDialog(bool restore){
 if(!CanEdit())return;
 try{
 Microsoft.Win32.FileDialog picker;
 if(restore)picker=new Microsoft.Win32.OpenFileDialog{Title="选择可信的 ReleaseDesk 迁移包"};
 else{
 Directory.CreateDirectory(E.BackupDir);
 picker=new Microsoft.Win32.SaveFileDialog{Title="保存到新文件",InitialDirectory=E.BackupDir,FileName=$"ReleaseDesk-{DateTime.Now:yyyyMMdd-HHmmss}.zip",OverwritePrompt=false};
 }
 picker.Filter="ReleaseDesk 迁移包|*.zip";
 if(picker.ShowDialog(this)!=true)return;
 var w=MigrationWindow(restore,picker.FileName,
 owner=>MessageBox.Show(owner,"确定用此迁移包替换本机配置和历史记录？","确认迁移",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes,
 result=>MessageBox.Show(this,result,"ReleaseDesk"));
 w.ShowDialog();
 }catch(Exception ex){MessageBox.Show(this,MigrationError(ex,restore),"ReleaseDesk",MessageBoxButton.OK,MessageBoxImage.Warning);}
 }
 Window MigrationWindow(bool restore,string file,Func<Window,bool> confirm,Action<string> notify){
 MigrationPassword password=null,repeat=null;
 var include=Check("打包已校验的安装包",false);
 var secret=Check(E.HasToken?"加密带走 GitHub Token":"当前没有可导出的 Token",false);
 secret.IsEnabled=E.HasToken;
 var description=Stack();var list=Stack();var buttons=Row();
 var progress=T("",13,Blue);var sync=Check("同步此电脑的定时任务和登录启动设置",true);
 var w=Dialog(restore?"从迁移包恢复":"创建迁移包",list,buttons);
 RestorePlan plan=null;
 if(restore){
 plan=E.Inspect(file);var doc=plan.Source;
 description.Children.Add(T($"备份于 {doc.Created.ToLocalTime():yyyy-MM-dd HH:mm}     ·     {doc.Settings.Repos.Count} 个仓库",17,TextColor,true));
 description.Children.Add(T($"{doc.Files.Count} 条下载记录    {doc.Logs.Count} 条日志    {doc.Payload.Count} 个安装包（{Size(doc.Payload.Values.Sum())}）",13,Muted));
 description.Children.Add(T("请只恢复你信任的迁移包。恢复会替换当前设置、仓库列表、下载记录和历史日志。原数据库将自动备份。",13,Muted));
 if(doc.TokenIncluded){
 password=new MigrationPassword(this,"迁移密码 · 验证后替换本机 Token");
 description.Children.Add(password.View);
 }
 else description.Children.Add(T("备份不含 Token，保留本机凭据。",13,Blue));
 list.Children.Add(Box(description));
 var dirs=Stack(T("恢复后的下载位置",16,TextColor,true),T("全局    "+plan.Target.Base));
 foreach(var r in plan.Target.Repos.Where(x=>x.Custom!=""))dirs.Children.Add(T(r.Name+"    "+plan.Target.Location(r),13,Muted));
 dirs.Children.Add(T("已根据当前程序位置和系统下载目录适配。同名异内容的安装包将另存。",12,Muted));
 if(plan.Target.UpdateRepo!="")dirs.Children.Add(T("应用更新来源    "+plan.Target.UpdateRepo,13,Blue));
 if(plan.Target.Proxy!="")dirs.Children.Add(T("网络代理    "+plan.Target.Proxy,13,Blue));
 dirs.Children.Add(sync);list.Children.Add(Box(dirs));
 }else{
 password=new MigrationPassword(this,"迁移密码 · 至少 10 个字符");
 repeat=new MigrationPassword(this,"再次输入");
 var fields=Stack(password.View,repeat.View);
 fields.Visibility=Visibility.Collapsed;
 secret.Checked+=(_,_)=>fields.Visibility=Visibility.Visible;
 secret.Unchecked+=(_,_)=>{fields.Visibility=Visibility.Collapsed;password.Clear();repeat.Clear();};
 list.Children.Add(Box(Stack(T("备份已保存的数据",17,TextColor,true),T($"{C.Repos.Count} 个仓库   ·   {E.Files.Count} 条下载记录   ·   {E.Logs.Count} 条日志",14),T(file,12,Muted))));
 list.Children.Add(Box(Stack(include,T("只复制当前各仓库目录下与记录哈希一致的文件，不会打包整个下载目录。",13,Muted),
 secret,fields,T("只有 Token 会加密，配置、日志及安装包在 ZIP 内可直接读取。请妥善保管迁移包，密码遗失后无法解密。",13,Muted))));
 }
 list.Children.Add(progress);
 var cancel=new CancellationTokenSource();bool running=false;
 w.Closed+=(_,_)=>{password?.Clear();repeat?.Clear();cancel.Dispose();};
 w.Deactivated+=(_,_)=>{password?.Hide();repeat?.Hide();};
 w.Closing+=(_,a)=>{if(running){a.Cancel=true;cancel.Cancel();}};
 buttons.Children.Add(B("取消",w.Close));
 buttons.Children.Add(Btn(restore?"确认恢复":"创建备份",async()=>{
 if(!CanEdit())return;
 if(!restore&&secret.IsChecked==true&&(password.Value.Length<10||string.IsNullOrWhiteSpace(password.Value)||password.Value!=repeat.Value)){progress.Text="迁移密码需至少 10 个字符，两次输入必须一致。";return;}
 if(restore&&password!=null&&password.Value.Length==0){progress.Text="此迁移包含加密 Token，请输入创建时设置的迁移密码。";return;}
 password?.Hide();repeat?.Hide();
 if(restore&&!confirm(w))return;
 running=true;list.IsEnabled=false;
 try{
 void Report(string message)=>progress.Text=message;
 string result=restore?await E.RestoreBundle(plan,password?.Value,Report,cancel.Token):await E.ExportBundle(file,include.IsChecked==true,secret.IsChecked==true?password.Value:null,Report,cancel.Token);
 if(restore){
 if(sync.IsChecked==true){
 try{SystemTasks.Register(C);E.Db.Save("registered",true);result+="\n系统任务已同步。";}
 catch(Exception ex){result+="\n系统任务未同步，请重新保存设置。"+ex.Message;}
 }else result+="\n未修改本机已有系统任务。请保存设置以同步。";
 }
 running=false;w.Close();if(restore)Theme();notify(result);
 }catch(OperationCanceledException){running=false;w.Close();}
 catch(Exception ex)when(running){
 progress.Text=MigrationError(ex,restore);
 progress.BringIntoView();
 }
 finally{running=false;list.IsEnabled=true;password?.Clear();repeat?.Clear();}
 },true));return w;
 }
}
