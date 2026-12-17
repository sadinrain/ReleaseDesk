using System.Windows.Input;
using System.Windows.Controls.Primitives;

partial class Desk {
 DockPanel mainHeader;
 StackPanel settingsTop;
 Prefs preferences;
 void Settings(){
  preferences=new Prefs(this);
  preferences.Start();
 }
 internal void FollowColors(){
  var mode=preferences?.Draft??C;
  if(mode.FollowSystem)SyncTheme(mode.EffectiveDark);
 }
 async Task<bool> LeavePreferences(){
  var p=preferences;
  if(p==null)return true;
  if(p.Saving)return false;
  if(!p.Dirty)return true;
  var answer=MessageBox.Show(this,"偏好设置有未保存的更改。是否保存？\n选择“否”将放弃这些修改。","离开偏好设置",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
  return answer==MessageBoxResult.No||answer==MessageBoxResult.Yes&&await p.Commit();
 }

 sealed partial class Prefs {
  readonly Desk d;
  const int EditorWidth=202;
  internal static readonly ResourceDictionary Skins=new(){
   Source=new Uri("pack://application:,,,/PreferenceStyles.xaml")
  };
  void Skin(Control control,string template){
   control.Template=(ControlTemplate)Skins[template];
  }
  Engine E=>d.E;
  Config Saved=>d.C;
  public Config Draft {get;private set;}
  public bool Saving {get;private set;}
  internal int Index {get;private set;}
  internal static readonly string[] Names={"常规","下载与存储","下载引擎","网络与 GitHub","备份与迁移","应用更新"};
  readonly StackPanel[] panels=new StackPanel[6];
  internal readonly Button[] tabs=new Button[6];
  readonly List<(int Tab,string Label,string Terms,FrameworkElement Target)> entries=new();
  readonly Dictionary<FrameworkElement,(int Tab,string Error)> errors=new();
  internal readonly Dictionary<string,TextBox> editors=new();
  internal readonly TextBox search;
  readonly Dictionary<TextBox,Action> validate=new();
  TextBlock state;
  Button save,undo;
  int building;
  bool ready;
  string tokenChange;
  bool defaultEngine;
  static readonly System.Reflection.PropertyInfo[] fields=typeof(Config).GetProperties().Where(p=>p.CanRead&&p.CanWrite).ToArray();
  int Count=>fields.Count(p=>p.Name==nameof(Config.Repos)?Serialize(Draft.Repos)!=Serialize(Saved.Repos):!Equals(p.GetValue(Draft),p.GetValue(Saved)))+(tokenChange!=null?1:0)+(defaultEngine?1:0);
  public bool Dirty=>Count>0||errors.Count>0;
  bool PathsChanged=>Draft.Root!=Saved.Root||Draft.Layout!=Saved.Layout;
  public Prefs(Desk owner){
   d=owner;Draft=Clone(Saved);search=d.Input();
  }
  static Visibility Show(bool visible)=>visible?Visibility.Visible:Visibility.Collapsed;
  TextBlock Label(string s,double size=14,Brush brush=null,bool bold=false){
   var t=d.T(s,size,brush,bold);t.Margin=new(0);return t;
  }
  FrameworkElement Glyph(string glyph,Brush color=null,int size=17){
   string vector=glyph switch {
    "\uE8B7"=>"M 2,7 Q 2,4 5,4 L 10,4 12,6 19,6 Q 22,6 22,9 L 22,17 Q 22,20 19,20 L 5,20 Q 2,20 2,17 Z M 2,10 L 22,10",
    "\uE8A5"=>"M 5,3 L 14,3 19,8 19,21 5,21 Z M 14,3 L 14,8 19,8 M 9,12 L 15,12 M 9,16 L 13,16",
    _=>null};
   if(vector!=null)return new System.Windows.Shapes.Path{Data=Geometry.Parse(vector),Stroke=color??d.Blue,StrokeThickness=1.45,Width=size,Height=size,Stretch=Stretch.Uniform,StrokeLineJoin=PenLineJoin.Round,VerticalAlignment=VerticalAlignment.Center};
   var t=Label(glyph,size,color??d.Blue);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t;
  }
  Button Small(string label,Action action){
   var b=d.B(label,action);b.Padding=new(11,6,11,6);b.Margin=new(3,0,0,0);return b;
  }
  static void Name(DependencyObject c,string s)=>System.Windows.Automation.AutomationProperties.SetName(c,s);
  public void Start(){
   var bar=new DockPanel{LastChildFill=false,Margin=new(0,0,0,12)};
   search.Width=166;search.Margin=new(0);search.Padding=new(11,6,6,6);Name(search,"搜索设置");
   var placeholder=Label("搜索设置   Ctrl+F",13,d.Muted);placeholder.Margin=new(12,0,0,0);placeholder.IsHitTestVisible=false;
   var box=new Grid{Margin=new(16,0,0,0),VerticalAlignment=VerticalAlignment.Center};box.Children.Add(search);box.Children.Add(placeholder);
   search.TextChanged+=(_,_)=>{placeholder.Visibility=Show(search.Text.Length==0);if(ready)ShowResults();};
   search.KeyDown+=(_,a)=>{
    if(a.Key==System.Windows.Input.Key.Escape)search.Clear();
    if(a.Key==System.Windows.Input.Key.Enter&&Matches().Any()){Jump(Matches().First().Target);a.Handled=true;}
   };
   state=Label("",12,d.Muted);state.Margin=new(6,0,8,0);
   undo=Small("撤销",()=>d.Theme());
   save=d.Btn("保存设置",async()=>await Commit(),true);
   var menu=Small("···",()=>{});
   menu.ToolTip="恢复当前分类或全部默认设置";Name(menu,"恢复默认设置");menu.FontWeight=FontWeights.Bold;
   var options=new ContextMenu{PlacementTarget=menu,Placement=PlacementMode.Bottom};
   foreach(bool all in new[]{false,true}){
    var item=new MenuItem{Header=all?"恢复全部默认设置":"恢复当前分类默认设置"};
    item.Click+=(_,_)=>ConfirmReset(all);options.Items.Add(item);
   }
   options.Opened+=(_,_)=>((MenuItem)options.Items[0]).IsEnabled=Index!=4;
   menu.Click+=(_,_)=>options.IsOpen=true;
   var buttons=d.Row(state,undo,save,menu);DockPanel.SetDock(buttons,Dock.Right);bar.Children.Add(buttons);
   bar.Children.Add(Label("偏好设置",26,d.TextColor,true));bar.Children.Add(box);
   bar.SizeChanged+=(_,a)=>{search.Width=a.NewSize.Width<710?138:166;};
   d.settingsTop.Children.Add(bar);
   var groups=new Grid{HorizontalAlignment=HorizontalAlignment.Left};
   for(int i=0;i<Names.Length;i++){
    int n=i;var tab=d.B(Names[n],()=>Select(n));
    Skin(tab,"Category");tab.FocusVisualStyle=(Style)Skins["KeyboardLine"];
    tab.Background=Brushes.Transparent;tab.BorderThickness=new(0);tab.Padding=new(2,8,2,10);tab.Margin=new(0);
    var host=new Border{Child=tab,BorderBrush=d.Blue,Margin=new(0,0,29,0)};
    groups.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});Grid.SetColumn(host,i);groups.Children.Add(host);tabs[i]=tab;
    Build(i);
   }
   d.settingsTop.Children.Add(new Border{Child=groups,BorderBrush=d.ButtonEdge,BorderThickness=new(0,0,0,1),Margin=new(0,0,6,15)});
   ready=true;
   Select(Math.Clamp(E.Db.Read("settingsTab",0),0,Names.Length-1),false);Changed();
  }
  public void FocusSearch(){search.Focus();search.SelectAll();}
  void Build(int tab){
   building=tab;
   entries.RemoveAll(x=>x.Tab==tab);
   foreach(var key in errors.Where(x=>x.Value.Tab==tab).Select(x=>x.Key).ToArray())errors.Remove(key);
   panels[tab]=tab switch {0=>General(),1=>Storage(),2=>EngineTab(),3=>Network(),4=>Backup(),_=>Update()};
  }
  internal Task Inspection {get;private set;}=Task.CompletedTask;
  internal void Select(int tab,bool remember=true){
   ready=false;search.Clear();ready=true;
   Index=tab;
   if(remember&&E.Db.Read("settingsTab",0)!=tab)E.Db.Save("settingsTab",tab);
   for(int i=0;i<tabs.Length;i++){
    var b=tabs[i];b.Foreground=i==tab?d.Blue:d.Muted;b.FontWeight=i==tab?FontWeights.SemiBold:FontWeights.Normal;
    ((Border)b.Parent).BorderThickness=new(0,0,0,i==tab?3:0);
   }
   d.body.Children.Clear();d.body.Children.Add(panels[tab]);d.scroll.ScrollToTop();
   if(tab==2)Inspection=RefreshEngine();
  }
  internal IEnumerable<(int Tab,string Label,string Terms,FrameworkElement Target)> Matches()=>
   entries.Where(x=>(x.Terms+" "+Names[x.Tab]).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase));
  void ShowResults(){
   if(string.IsNullOrWhiteSpace(search.Text)){Select(Index,false);return;}
   d.body.Children.Clear();d.scroll.ScrollToTop();
   foreach(var x in Matches()){
    var b=d.B("",()=>Jump(x.Target));b.HorizontalAlignment=HorizontalAlignment.Stretch;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    b.Content=d.Split(Label(x.Label),Label(Names[x.Tab]+"    ›",13,d.Muted));
    b.Margin=new(0,0,0,6);b.Padding=new(16,12,16,12);d.body.Children.Add(b);
   }
   if(d.body.Children.Count==0)d.body.Children.Add(Label("未找到相关设置，请换个关键词。",14,d.Muted));
  }
  internal bool HasErrors=>errors.Count!=0;
  internal void Jump(FrameworkElement target){
   var ancestors=new HashSet<DependencyObject>();
   for(DependencyObject part=target;part!=null;part=LogicalTreeHelper.GetParent(part))ancestors.Add(part);
   var hit=entries.FirstOrDefault(x=>ancestors.Contains(x.Target));
   if(hit.Target==null)return;
   Select(hit.Tab);
   for(DependencyObject node=target;node!=null;node=LogicalTreeHelper.GetParent(node))if(node is Expander ex)ex.IsExpanded=true;
   d.UpdateLayout();hit.Target.BringIntoView();
   d.Dispatcher.InvokeAsync(()=>{if(hit.Target.IsDescendantOf(d.body))hit.Target.BringIntoView();},System.Windows.Threading.DispatcherPriority.Loaded);
   if(target is TextBox input)input.Focus();else hit.Target.Focus();
   var ring=new System.Windows.Media.Animation.DoubleAnimation(1,0,TimeSpan.FromSeconds(1.8));
   if(hit.Target is Border row&&row.Tag is Border highlight)highlight.BeginAnimation(UIElement.OpacityProperty,ring);
  }
  void Changed(){
   if(!ready)return;
   int count=Count;
   state.Text=errors.Count>0?$"{errors.Count} 项需修正":count==0?"✓  已保存":$"{count} 项未保存";
   state.Foreground=errors.Count>0?d.ColorOf(d.appliedDark?"#FFADB0":"#B62532"):d.Muted;
   undo.Visibility=Show(Dirty);save.Content=PathsChanged?"预览并保存":"保存设置";
  }
  void Flag(FrameworkElement control,TextBlock label,string message,int tab){
   if(message==null)errors.Remove(control);else errors[control]=(tab,message);
   label.Text=message??"";label.Visibility=Show(message!=null);Changed();
  }
  StackPanel Validate(TextBox input,string title,Func<string,string> check){
   var warning=Label("",12,d.ColorOf(d.appliedDark?"#FFADB0":"#B62532"));warning.Margin=new(0,3,0,0);warning.MaxWidth=300;
   int tab=building;if(editors.TryGetValue(title,out var old))validate.Remove(old);editors[title]=input;Name(input,title);
   void Run()=>Flag(input,warning,check(input.Text.Trim()),tab);
   validate[input]=Run;input.TextChanged+=(_,_)=>Run();Run();
   return d.Stack(input,warning);
  }
  StackPanel NumericEditor(TextBox t,string title,string unit,Func<string,string> check){
   // Reserve the same unit column even for counts. Validation goes below both columns.
   t.Width=148;t.Margin=new(0);t.Padding=new(11,5,8,5);
   t.TextAlignment=TextAlignment.Left;t.HorizontalContentAlignment=HorizontalAlignment.Left;
   t.HorizontalAlignment=HorizontalAlignment.Left;
   t.VerticalContentAlignment=VerticalAlignment.Center;
   t.BorderBrush=d.ButtonEdge;t.Foreground=d.TextColor;t.Background=d.Paper;
   var editor=Validate(t,title,check);
   editor.Width=EditorWidth;
   editor.Children.Remove(t);
   var suffix=Label(unit,13,d.Muted);suffix.Margin=new(8,0,0,0);
   var line=new DockPanel();line.Children.Add(t);line.Children.Add(suffix);
   editor.Children.Insert(0,line);
   return editor;
  }
  FrameworkElement Number(string title,int value,int min,int max,Action<int> set,string unit=""){
   return NumericEditor(d.Input(value.ToString()),title,unit,s=>{
    if(!int.TryParse(s,out var n)||n<min||n>max)return max==int.MaxValue?$"请输入 ≥ {min} 的整数":$"请输入 {min}–{max} 的整数";
    set(n);return null;
   });
  }
  ComboBox Choice(int index,string[] choices,Action<int> set,int width=EditorWidth){
   var c=d.Combo(index,choices);c.Margin=new(0);c.MinWidth=0;c.Width=width;
   Skin(c,"Choice");c.ItemContainerStyle=(Style)Skins["ChoiceItem"];
   c.BorderBrush=d.ButtonEdge;c.Foreground=d.TextColor;c.Background=d.Paper;
   c.MaxDropDownHeight=300;c.FontSize=13;c.FocusVisualStyle=null;
   c.SelectionChanged+=(_,_)=>{if(c.SelectedIndex>=0){set(c.SelectedIndex);Changed();}};return c;
  }
  static readonly ControlTemplate ToggleSkin=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
   <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="CheckBox">
    <Border Background="Transparent" Padding="2,6">
     <Border x:Name="track" Background="#818EA4" CornerRadius="11" Width="40" Height="22" Padding="3">
      <Ellipse x:Name="thumb" Fill="White" Width="16" Height="16" HorizontalAlignment="Left"/>
     </Border>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property="IsChecked" Value="True"><Setter TargetName="track" Property="Background" Value="#2464DA"/><Setter TargetName="thumb" Property="HorizontalAlignment" Value="Right"/></Trigger>
     <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="track" Property="Opacity" Value="0.83"/></Trigger>
     <Trigger Property="IsEnabled" Value="False"><Setter TargetName="track" Property="Opacity" Value="0.45"/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate>
   """);
  CheckBox Toggle(bool initial,Action<bool> set){
   var c=new CheckBox{Width=44,MinWidth=0,IsChecked=initial,Template=ToggleSkin,Cursor=Cursors.Hand};
   c.Click+=(_,_)=>{set(c.IsChecked==true);Changed();};return c;
  }
  Border Setting(string name,string hint,FrameworkElement control,string terms="",FrameworkElement extra=null){
   var text=Label(name);var desc=Label(hint,12.5,d.Muted);desc.Margin=new(0,3,0,0);desc.Visibility=Show(hint!="");
   var left=d.Stack(text,desc);left.VerticalAlignment=VerticalAlignment.Center;
   var grid=new Grid{MinHeight=38};grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
   left.Margin=new(0,0,12,0);control.VerticalAlignment=VerticalAlignment.Center;control.HorizontalAlignment=HorizontalAlignment.Right;
   Name(control,name);grid.Children.Add(left);Grid.SetColumn(control,1);grid.Children.Add(control);
   grid.SizeChanged+=(_,a)=>{
    bool wrap=a.NewSize.Width<650&&control.ActualWidth>265;
    if(wrap&&grid.RowDefinitions.Count==0){
     grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
     Grid.SetRow(control,1);Grid.SetColumn(control,0);Grid.SetColumnSpan(control,2);control.HorizontalAlignment=HorizontalAlignment.Left;left.Margin=new(0,0,0,6);
    }else if(!wrap&&grid.RowDefinitions.Count!=0){
     grid.RowDefinitions.Clear();Grid.SetRow(control,0);Grid.SetColumn(control,1);Grid.SetColumnSpan(control,1);control.HorizontalAlignment=HorizontalAlignment.Right;left.Margin=new(0,0,12,0);
    }
   };
   var stack=d.Stack(grid);if(extra!=null)stack.Children.Add(extra);
   var overlay=new Border{Background=d.Tint,Opacity=0,IsHitTestVisible=false,CornerRadius=new(6)};
   var layers=new Grid();layers.Children.Add(overlay);layers.Children.Add(stack);
   var row=new Border{Child=layers,Padding=new(0,11,0,11),Tag=overlay,Focusable=true,BorderBrush=d.Bg};
   entries.Add((building,name,name+" "+hint+" "+terms,row));return row;
  }
  Border Card(params FrameworkElement[] rows){
   var stack=d.Stack();
   foreach(var row in rows){
    if(stack.Children.Count!=0)stack.Children.Add(new Border{Background=d.Bg,Height=1.5});
    stack.Children.Add(row);
   }
   return new Border{Background=d.Paper,Padding=new(20,1,20,1),CornerRadius=new(11),Child=stack};
  }
  StackPanel Group(string icon,string title,FrameworkElement content){
   var label=Label(title,16,d.TextColor,true);label.Margin=new(9,0,0,0);
   var head=d.Row(Glyph(icon),label);head.Margin=new(0,0,0,9);
   var p=d.Stack(head,content);p.Margin=new(0,0,0,17);return p;
  }
  Expander More(string title,params FrameworkElement[] fields){
   var exp=new Expander{Header=title,Content=d.Stack(fields),HorizontalContentAlignment=HorizontalAlignment.Stretch,
    Foreground=d.Blue,Padding=new(0),Margin=new(0),BorderThickness=new(0),Background=Brushes.Transparent};
   Skin(exp,"Disclosure");
   entries.Add((building,title,title,exp));return exp;
  }
 }
 protected override void OnPreviewKeyDown(KeyEventArgs e){
  base.OnPreviewKeyDown(e);
  if(page!=3&&e.Key==System.Windows.Input.Key.F&&Keyboard.Modifiers==ModifierKeys.Control&&workSearch!=null){workSearch.Focus();workSearch.SelectAll();e.Handled=true;}
  if(page==3&&preferences!=null&&e.Key==System.Windows.Input.Key.F&&Keyboard.Modifiers==ModifierKeys.Control){preferences.FocusSearch();e.Handled=true;}
 }
}
