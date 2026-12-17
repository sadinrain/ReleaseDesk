using System.Runtime.InteropServices;

// IFileOperation with FOFX_RECYCLEONDELETE. Never fall back to File.Delete.
static class ShellBin {
 [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Operations {
 void Advise();void Unadvise();void SetOperationFlags(uint flags);
 void SetProgressMessage();void SetProgressDialog();void SetProperties();void SetOwnerWindow(IntPtr hwnd);
 void ApplyPropertiesToItem();void ApplyPropertiesToItems();void RenameItem();void RenameItems();
 void MoveItem();void MoveItems();void CopyItem();void CopyItems();
 void DeleteItem(IntPtr item,IntPtr sink);void DeleteItems();void NewItem();void PerformOperations();
 void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,PreserveSig=false)]
 static extern void SHCreateItemFromParsingName(string path,IntPtr ctx,ref Guid iid,out IntPtr item);
 public static void Send(string file){
 if(new DriveInfo(Path.GetPathRoot(file)).DriveType!=DriveType.Fixed)
 throw new IOException("仅支持本地固定磁盘上的回收站操作，已跳过");
 var ops=(Operations)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
 IntPtr item=IntPtr.Zero;
 try{
 var id=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
 SHCreateItemFromParsingName(file,IntPtr.Zero,ref id,out item);
 ops.SetOwnerWindow(new System.Windows.Interop.WindowInteropHelper(Application.Current.MainWindow).Handle);
 ops.SetOperationFlags(0x00080000|0x0004|0x0400);
 ops.DeleteItem(item,IntPtr.Zero);ops.PerformOperations();ops.GetAnyOperationsAborted(out var aborted);
 if(aborted)throw new IOException("已取消回收操作");
 }finally{if(item!=IntPtr.Zero)Marshal.Release(item);Marshal.FinalReleaseComObject(ops);}
 }
}
partial class Desk {
 async Task LocalTools(bool clean,Repo only=null){
 if(!CanEdit())return;
 using var stop=new CancellationTokenSource();
 var text=T("准备扫描…",13,Muted);var offline=Check("仅离线扫描 · 使用历史索引和已有缓存",E.Paused);
 var list=Stack(Box(Stack(T(clean?"核对重复安装包":"重建下载记录",17,TextColor,true),
 T(clean?"按 SHA-256 核对同目录副本及独立目录与全局目录中的历史副本。跨目录时优先保留独立目录中的安装包。":"先校验本地文件。在线模式优先使用 10 分钟内的发布缓存，限流或断网时自动回退。",13,Muted),text)));
 if(!clean){list.Children.Add(offline);list.Children.Add(T(E.QuotaText,13,Muted));}var buttons=Row();var w=Dialog(clean?"清理重复文件":"扫描本地文件",list,buttons);
 bool working=false;
 w.Closing+=(_,a)=>{if(working){stop.Cancel();a.Cancel=true;}};
 buttons.Children.Add(B("取消",w.Close));
 buttons.Children.Add(Btn("开始扫描",async()=>{
 if(!CanEdit())return;
 working=true;buttons.Children.Clear();buttons.Children.Add(B("停止",()=>stop.Cancel()));
 List<Duplicate> pairs=null;
 try{
 void Report(string path)=>text.Text="正在检查   "+path;
 await Task.Yield();
 if(!clean){offline.IsEnabled=false;text.Text=await E.ScanLocal(Report,stop.Token,offline:offline.IsChecked==true);return;}
 E.Busy=true;pairs=only==null?await E.Duplicates(Report,stop.Token):await E.CrossCopies(Report,stop.Token,only);
 }catch(OperationCanceledException){text.Text="已停止扫描";return;}
 catch(Exception ex){text.Text="扫描失败 · "+ex.Message;return;}
 finally{working=false;E.Busy=false;buttons.Children.Clear();buttons.Children.Add(B("关闭",w.Close));}
 if(pairs.Count==0){text.Text="未找到内容相同的安装包。";return;}
 var choices=new List<(Duplicate Pair,CheckBox Pick)>();
 void Summary(){
 var chosen=choices.Where(x=>x.Pick.IsChecked==true).ToArray();
 text.Text=$"找到 {pairs.Count} 个副本，已选 {chosen.Length} 个，共 {Size(chosen.Sum(x=>x.Pair.Bytes))}。清空回收站后才会释放空间。";
 }
 foreach(var group in pairs.GroupBy(p=>p.Keep)){
 var section=Stack(T("保留   "+Path.GetFileName(group.Key),15,TextColor,true),T(Path.GetDirectoryName(group.Key),12,Muted));
 foreach(var pair in group){
 var check=Check("",false);check.Content=T((pair.CrossRepo==null?"移入回收站   ":"跨目录 · 移入回收站   ")+pair.Copy+"   ·   "+Size(pair.Bytes),13);
 check.Click+=(_,_)=>Summary();section.Children.Add(check);choices.Add((pair,check));}
 list.Children.Add(Box(section));}
 Summary();
 buttons.Children.Add(B("全选",()=>{foreach(var x in choices)x.Pick.IsChecked=true;Summary();}));
 buttons.Children.Add(B("取消全选",()=>{foreach(var x in choices)x.Pick.IsChecked=false;Summary();}));
 buttons.Children.Add(Btn("移入回收站",async()=>{
 if(!CanEdit())return;
 var selected=choices.Where(x=>x.Pick.IsChecked==true).Select(x=>x.Pair).ToArray();
 if(selected.Length==0){MessageBox.Show(w,"请先勾选需要清理的副本。");return;}
 if(MessageBox.Show(w,$"将所选 {selected.Length} 个副本（{Size(selected.Sum(p=>p.Bytes))}）移入回收站？\n每组均会保留上方列出的文件。","确认清理",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
 working=true;E.Busy=true;buttons.IsEnabled=false;list.IsEnabled=false;
 int done=0;
 try{
 foreach(var pair in selected){
 if(stop.IsCancellationRequested)break;
 text.Text="重新校验   "+pair.Copy;
 try{await E.Recycle(pair,ShellBin.Send);done++;}
 catch(Exception ex){E.Log("清理跳过",pair.Copy+" · "+ex.Message);}
 }
 }finally{E.Busy=false;working=false;E.Refresh();}
 MessageBox.Show(w,$"已移入回收站 {done} 个，未完成 {selected.Length-done} 个。详情见更新记录。","清理结果");w.Close();
 },true));
 },true));w.ShowDialog();
 }
}

