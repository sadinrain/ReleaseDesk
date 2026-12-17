using Wpf.Ui.Appearance;
partial class Config {
 public bool FollowSystem {get;set;}
 internal static bool SystemDark(){
 try{return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is int n&&n==0;}
 catch{return false;}
 }
 internal bool EffectiveDark=>FollowSystem?SystemDark():Dark;
}
partial class Desk {
 readonly SolidColorBrush Bg=new(),Paper=new(),TextColor=new(),Muted=new(),Blue=new(),Tint=new(),ButtonEdge=new();
 bool appliedDark;
 void Palette(bool dark){
 appliedDark=dark;WorkColors(dark);
 void Set(SolidColorBrush brush,string night,string day)=>brush.Color=((SolidColorBrush)ColorOf(dark?night:day)).Color;
 Set(Bg,"#191C23","#F4F6FA");Set(Paper,"#252935","#FFFFFF");
 Set(TextColor,"#F1F4FA","#19253B");Set(Muted,"#B2BCCD","#566780");
 Set(Blue,"#8DB9FF","#2159CB");Set(Tint,"#303D59","#E6EEFF");
 Set(ButtonEdge,"#50576B","#CCD4E1");
 // WPF can freeze template resources. Keep the live palette brushes mutable.
 var resources=Application.Current.Resources;
 resources["PrefAccent"]=Blue.Clone();
 resources["PrefTint"]=Tint.Clone();
 resources["PrefText"]=TextColor.Clone();
 resources["PrefMuted"]=Muted.Clone();
 }
 internal void SyncTheme(bool dark){
 if(appliedDark==dark)return;
 // Keep the native title bar under Windows control, as at startup.
 var dictionaries=Application.Current.Resources.MergedDictionaries;
 var theme=dictionaries.OfType<Wpf.Ui.Markup.ThemesDictionary>().Single();
 dictionaries[dictionaries.IndexOf(theme)]=new Wpf.Ui.Markup.ThemesDictionary{
  Theme=dark?ApplicationTheme.Dark:ApplicationTheme.Light
 };
 Palette(dark);
 }
 static readonly ControlTemplate ButtonSkin=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
 <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
 <Grid>
  <Border Background="{TemplateBinding Background}" BorderThickness="{TemplateBinding BorderThickness}" BorderBrush="{TemplateBinding BorderBrush}" CornerRadius="6"/>
  <Border x:Name="shade" CornerRadius="6" Background="#00000000"/>
  <ContentPresenter Margin="{TemplateBinding Padding}" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center" TextElement.Foreground="{TemplateBinding Foreground}"/>
  <Border x:Name="ring" CornerRadius="6" BorderThickness="2" IsHitTestVisible="False"/>
 </Grid>
 <ControlTemplate.Triggers>
  <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="shade" Property="Background" Value="#17002058"/></Trigger>
  <Trigger Property="IsPressed" Value="True"><Setter TargetName="shade" Property="Background" Value="#38001340"/></Trigger>
  <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="ring" Property="BorderBrush" Value="#619DFB"/></Trigger>
  <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.65"/></Trigger>
 </ControlTemplate.Triggers>
 </ControlTemplate>
 """);
}
