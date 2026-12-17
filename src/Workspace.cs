using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;

partial class Desk {
 readonly double[] offsets=new double[3];
 readonly int[] category=new int[3];
 readonly string[] searches={"","",""};
 static readonly string[][] categories={
  new[]{"全部","有更新","已是最新","任务中","异常","已停用"},
  new[]{"全部任务","下载中","等待中","已暂停","失败","已完成","已取消"},
  new[]{"全部记录","版本检查","下载","文件管理","异常"}
 };
 readonly List<(Border Line,Button Button)> workTabs=new();
 TextBox workSearch;
 TextBlock taskCount;
 readonly SolidColorBrush edge=new(),ok=new(),bad=new(),amber=new(),goodBg=new(),badBg=new(),waitBg=new(),flat=new();
 void WorkColors(bool dark){
  void Set(SolidColorBrush b,string night,string day)=>b.Color=((SolidColorBrush)ColorOf(dark?night:day)).Color;
  Set(edge,"#373E50","#E4E9F1");Set(ok,"#7BDDB0","#146F51");Set(bad,"#FFA19A","#AC3538");Set(amber,"#FFCC71","#905108");
  Set(goodBg,"#153C36","#E5F6EF");Set(badBg,"#492B34","#FFF0ED");Set(waitBg,"#453824","#FFF5DA");Set(flat,"#353D4D","#EFF2F7");
 }
 TextBlock Label(string text,double size=14,Brush brush=null,bool bold=false){
  var label=T(text,size,brush,bold);label.Margin=new(0);return label;
 }
 TextBlock Short(string text,double size=13,Brush brush=null,bool bold=false){
  var label=Label(text,size,brush,bold);label.TextWrapping=TextWrapping.NoWrap;
  label.TextTrimming=TextTrimming.CharacterEllipsis;label.ToolTip=text;return label;
 }
 TextBlock Symbol(string text,Brush color=null,int size=16){
  var icon=Label(text,size,color??Blue);icon.FontFamily=new FontFamily("Segoe MDL2 Assets");return icon;
 }
 static FrameworkElement Space(FrameworkElement element,double left=0,double top=0,double right=0,double bottom=0){
  element.Margin=new(left,top,right,bottom);return element;
 }
 static Grid Columns(params (double width,FrameworkElement view)[] cells){
  var grid=new Grid();
  foreach(var (width,element) in cells){
   grid.ColumnDefinitions.Add(new(){Width=width==0?GridLength.Auto:width<0?new(-width,GridUnitType.Star):new(width)});
   Grid.SetColumn(element,grid.Children.Count);grid.Children.Add(element);
  }
  return grid;
 }
 static void Accessible(DependencyObject c,string name)=>AutomationProperties.SetName(c,name);
 Border PanelCard(UIElement child)=>new(){Child=child,Background=Paper,BorderBrush=edge,BorderThickness=new(1),CornerRadius=new(12)};
 Border Rule(UIElement child,bool line=true,int y=12)=>new(){Child=child,BorderBrush=edge,BorderThickness=new(0,line?1:0,0,0),Padding=new(15,y,15,y)};
 Border TagBadge(string text,Brush color,string glyph=null){
  var background=color==ok?goodBg:color==bad?badBg:color==amber?waitBg:color==Blue?Tint:flat;
  var label=Short(text,12,color);
  return new(){Background=background,CornerRadius=new(6),Padding=new(7,4,7,4),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
   Child=glyph==null?label:Columns((0,Space(Symbol(glyph,color,12),0,0,5)),(-1,label))};
 }
 Button Tiny(Button b,bool soft=false){
  b.FontSize=13;b.MinHeight=31;b.Padding=new(10,5,10,5);b.Margin=new(1,0,3,0);
  if(soft){b.Foreground=Blue;b.Background=Tint;b.BorderThickness=new(0);}
  return b;
 }
 Button Link(string title,Func<Task> click,FrameworkElement content=null){
  var b=Btn(title,click);b.Padding=new(0);b.Margin=new(0);b.BorderThickness=new(0);b.MinHeight=0;
  b.Template=(ControlTemplate)Prefs.Skins["Category"];b.FocusVisualStyle=(Style)Prefs.Skins["KeyboardLine"];
  b.Foreground=Blue;b.Background=Brushes.Transparent;b.Cursor=Cursors.Hand;
  if(content!=null)b.Content=content;Accessible(b,title);return b;
 }
 Button IconBtn(string glyph,string tip,Action action){
  var b=B("",action);b.Background=Brushes.Transparent;b.BorderThickness=new(0);
  b.Content=glyph=="\uE8B7"?new System.Windows.Shapes.Path{
   Data=Geometry.Parse("M2,7 Q2,4 5,4 L10,4 12,6 19,6 Q22,6 22,9 L22,17 Q22,20 19,20 L5,20 Q2,20 2,17 Z M2,10 L22,10"),
   Width=16,Height=14,Stroke=Muted,StrokeThickness=1.3,Stretch=Stretch.Fill}:Symbol(glyph,Muted,16);b.ToolTip=tip;Accessible(b,tip);b.Padding=new(0);b.Margin=new(0);b.Width=31;b.MinHeight=31;return b;
 }
 Button Options(string title,Action<ContextMenu> fill){
  Button b=null;b=IconBtn("\uE712",title,()=>{
   var menu=new ContextMenu{Placement=PlacementMode.Bottom,PlacementTarget=b,Background=Paper,Foreground=TextColor};
   fill(menu);menu.IsOpen=true;
  });return b;
 }
 void Option(ContextMenu menu,string title,Func<Task> action,bool danger=false){
  var item=new MenuItem{Header=title,Foreground=danger?bad:TextColor};
  item.Click+=async(_,_)=>await Guard(action);menu.Items.Add(item);
 }
 void Command(ContextMenu menu,string title,Action action,bool danger=false)=>Option(menu,title,()=>{action();return Task.CompletedTask;},danger);
 ComboBox Selector(string name,string[] choices,int index,int width,Action<int> apply){
  var box=Combo(index,choices);box.Width=width;box.MinWidth=0;box.Margin=new(9,0,0,0);box.FontSize=13;box.MaxDropDownHeight=320;
  box.Template=(ControlTemplate)Prefs.Skins["Choice"];box.ItemContainerStyle=(Style)Prefs.Skins["ChoiceItem"];
  box.BorderBrush=ButtonEdge;box.Foreground=TextColor;box.Background=Paper;Accessible(box,name);
  box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0){apply(box.SelectedIndex);ResetResults();}};return box;
 }
 FrameworkElement Search(string hint){
  var box=workSearch=Input(searches[page]);box.Margin=new(0);box.Padding=new(33,6,30,6);box.FontSize=13;
  Accessible(box,hint);box.ToolTip=hint+"  Ctrl+F";
  var label=Label(hint,13,Muted);label.Margin=new(34,0,0,0);label.IsHitTestVisible=false;
  var icon=Symbol("\uE721",Muted,14);icon.Margin=new(11,0,0,0);icon.HorizontalAlignment=HorizontalAlignment.Left;icon.IsHitTestVisible=false;
  var clear=IconBtn("\uE711","清空搜索",()=>{box.Clear();box.Focus();});clear.HorizontalAlignment=HorizontalAlignment.Right;
  var field=new Grid{HorizontalAlignment=HorizontalAlignment.Stretch};
  foreach(var child in new FrameworkElement[]{box,label,icon,clear})field.Children.Add(child);
  void Mark(){bool empty=box.Text=="";label.Visibility=empty?Visibility.Visible:Visibility.Collapsed;clear.Visibility=empty?Visibility.Collapsed:Visibility.Visible;}
  Mark();box.TextChanged+=(_,_)=>{Mark();searches[page]=box.Text;ResetResults();};
  box.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)box.Clear();};return field;
 }
 void ResetWorkspace(){
  workTabs.Clear();workSearch=null;meters.Clear();speedLabel=null;updatesButton=null;
 }
 void BuildWorkspace(){
  var strip=new Grid{HorizontalAlignment=HorizontalAlignment.Left};
  for(int k=0;k<categories[page].Length;k++){
   int index=k;var tab=B("",()=>{category[page]=index;ResetResults();});tab.Template=(ControlTemplate)Prefs.Skins["Category"];
   tab.Padding=new(1,8,1,10);tab.Margin=new(0);tab.FontSize=14;tab.FocusVisualStyle=(Style)Prefs.Skins["KeyboardLine"];
   var line=new Border{BorderBrush=Blue,Child=tab,Margin=new(0,0,page==1?17:25,0)};
   strip.ColumnDefinitions.Add(new(){Width=GridLength.Auto});Grid.SetColumn(line,k);strip.Children.Add(line);workTabs.Add((line,tab));
  }
  settingsTop.Children.Add(new Border{Child=strip,BorderBrush=ButtonEdge,BorderThickness=new(0,0,0,1),Margin=new(0,0,6,15)});
  if(page==0)LibraryTools();else if(page==1)TaskTools();else HistoryTools();
  DrawWork();
 }
 void Counts<TItem>(IReadOnlyList<TItem> source,Func<TItem,int,bool> matches){
  for(int k=0;k<workTabs.Count;k++){
   var (line,tab)=workTabs[k];bool active=k==category[page];int n=source.Count(x=>matches(x,k));
   tab.Content=categories[page][k]+"  "+n;
   tab.Foreground=active?Blue:Muted;tab.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
   line.BorderThickness=new(0,0,0,active?3:0);
   line.Visibility=page==1&&k==6&&n==0&&!active?Visibility.Collapsed:Visibility.Visible;
  }
 }
 void ResetResults(){historyLimit=40;scroll.ScrollToTop();DrawWork();}
 void DrawWork(){
  if(page==3||workTabs.Count==0)return;
  body.Children.Clear();
  if(page==0)Library();else if(page==1)Tasks();else History();
 }
 void RefreshWork(){DrawWork();Tick();}
 void Empty(string hint,string text,Action action){
  var view=Stack(Label(hint,15,Muted),Space(B(text,action),0,15));
  view.HorizontalAlignment=HorizontalAlignment.Center;view.Margin=new(0,38,0,38);body.Children.Add(PanelCard(view));
 }
 FrameworkElement Picture(Repo repo){
  var img=new Image{Width=38,Height=38,Stretch=Stretch.UniformToFill,Clip=new RectangleGeometry(new Rect(0,0,38,38),9,9)};
  var letter=Label(repo.Name[..1].ToUpperInvariant(),16,Blue,true);letter.HorizontalAlignment=HorizontalAlignment.Center;
  var grid=new Grid{Width=38,Height=38};grid.Children.Add(letter);grid.Children.Add(img);
  _=Avatar(repo.Id,img);
  return new Border{Child=grid,Background=Tint,CornerRadius=new(9),Width=38,Height=38,VerticalAlignment=VerticalAlignment.Center};
 }
}
