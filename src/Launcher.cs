using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;

namespace LarpDashboard {
public static class Config {
 public static string ResolveRoot(string selection){
  string path=Path.GetFullPath(selection.Trim().Trim('"'));
  if(File.Exists(path)&&Path.GetFileName(path).Equals("larp.exe",StringComparison.OrdinalIgnoreCase))path=Path.GetDirectoryName(path);
  if(File.Exists(Path.Combine(path,"bin","larp.exe")))return path;
  string trimmed=path.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
  if(Path.GetFileName(trimmed).Equals("bin",StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(path,"larp.exe")))return Directory.GetParent(trimmed).FullName;
  return path;
 }
 public static Dictionary<string,string> Read(string path) {
  var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase); string section="";
  if(!File.Exists(path)) return result;
  foreach(var raw in File.ReadAllLines(path)) {
   var line=raw.Trim(); if(line.StartsWith("[")) {section=line.Trim('[',']');continue;}
   var m=Regex.Match(line,@"^(\w+)\s*=\s*([^;#]*?)\s*(?:[;#].*)?$");
   if(m.Success) result[section+"/"+m.Groups[1].Value]=m.Groups[2].Value.Trim();
  } return result;
 }
 public static string Patch(string original, IDictionary<string,string> updates) {
  var remaining=new Dictionary<string,string>(updates,StringComparer.OrdinalIgnoreCase);
  var lines=Regex.Split(original,"\r?\n").ToList(); string section="";
  for(int i=0;i<lines.Count;i++) {
   var trimmed=lines[i].Trim(); if(trimmed.StartsWith("[")) {section=trimmed.Trim('[',']');continue;}
   var m=Regex.Match(lines[i],@"^(\s*)(\w+)(\s*=\s*)([^;#]*?)(\s*(?:[;#].*)?)$");
   if(!m.Success) continue; var key=section+"/"+m.Groups[2].Value;
   if(remaining.ContainsKey(key)) {lines[i]=m.Groups[1].Value+m.Groups[2].Value+m.Groups[3].Value+remaining[key]+m.Groups[5].Value;remaining.Remove(key);}
  }
  foreach(var group in remaining.GroupBy(k=>k.Key.Split('/')[0])) {
   int start=lines.FindIndex(l=>l.Trim().Equals("["+group.Key+"]",StringComparison.OrdinalIgnoreCase));
   int insert=lines.Count;
   if(group.Key=="") {insert=lines.FindIndex(l=>l.Trim().StartsWith("["));if(insert<0)insert=lines.Count;}
   else if(start<0) {lines.Add("["+group.Key+"]");insert=lines.Count;} else {
    int next=lines.FindIndex(start+1,l=>l.Trim().StartsWith("[")); if(next>=0)insert=next;
   }
   foreach(var kv in group) lines.Insert(insert++,kv.Key.Substring(kv.Key.IndexOf('/')+1)+" = "+kv.Value);
  }
  return string.Join("\r\n",lines);
 }
 // The modern Explorer-style folder picker (address bar, pasteable path, sidebar) instead of the old
 // tree-only FolderBrowserDialog. Falls back to that old dialog if the native one can't be created.
 public static string PickFolder(string title,string initialDirectory){
  System.Windows.Interop.WindowInteropHelper owner=null;
  try{owner=new System.Windows.Interop.WindowInteropHelper(Application.Current.MainWindow);return NativeFolderPicker.Pick(owner.Handle,title,initialDirectory);}
  catch{
   using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description=title}){
    if(!string.IsNullOrEmpty(initialDirectory)&&System.IO.Directory.Exists(initialDirectory))dialog.SelectedPath=initialDirectory;
    return dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK?dialog.SelectedPath:null;
   }
  }
 }
 public static string BackupRoot;
 public static void Write(string path,string text) {
  if(File.Exists(path)&&File.ReadAllText(path)==text)return;
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  // Keep config backups out of the install root (they used to pile up loose beside the file, e.g.
  // "sousa-update-state.xml.dashboard-20261208-124036-575.bak") — one tidy folder instead.
  if(File.Exists(path)){
   string backupDir=BackupRoot??Path.Combine(Path.GetDirectoryName(path),"launcher-backups","config");Directory.CreateDirectory(backupDir);
   File.Copy(path,Path.Combine(backupDir,Path.GetFileName(path)+".dashboard-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".bak"),false);
  }
  string temp=path+".dashboard.tmp"; File.WriteAllText(temp,text,new UTF8Encoding(false));
  if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
 }
 public static string Env(string text,string key,string value) {
  if(!Regex.IsMatch(key,@"^LARP_[A-Z0-9_]+$")||!Regex.IsMatch(value,@"^[a-zA-Z0-9 _,./-]+$"))throw new Exception("Invalid runtime setting.");
  string line="$env:"+key+" = '"+value+"'";
  string pattern=@"(?m)^[ \t]*\$env:"+Regex.Escape(key)+@"\s*=.*$";
  if(Regex.IsMatch(text,pattern))return Regex.Replace(text,pattern,m=>line);
  const string anchor="$env:LARP_TRAINER = '1'";
  if(!text.Contains(anchor))throw new Exception("This launch script is different. Runtime edits need the matching Sousa launcher.");
  return text.Replace(anchor,anchor+"\r\n"+line);
 }
}
class Field {public string Key,Initial;public ComboBox Box; public bool Runtime,Option;}
partial class Launcher {
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);
 Window window; TextBox rootBox; TextBlock status,badge,summary; TabControl tabs;
 Button save,play; readonly List<Field> fields=new List<Field>();
 Border warmCard;ProgressBar warmBar;TextBlock warmStage,warmDetail,warmElapsed,warmLatest;TextBox warmOutput;
 WarmProgress warmProgress;readonly Stopwatch warmClock=new Stopwatch();readonly Queue<string> warmLines=new Queue<string>();
 string root; ComboBox console; CheckBox intro; Process child; bool busy,loadedConfiguration;
 Dictionary<string,string> launchEnv=new Dictionary<string,string>();
 // Larp keeps its data in <Larp>\data when launch.ps1 sets LARP_DATA_DIR (Sousa's build does);
 // otherwise in %LOCALAPPDATA%\larp\data. Use whichever holds the game's settings.
 string DataDir {get{
  string local=Path.Combine(root,"data");if(File.Exists(Path.Combine(local,"7952987A","settings.ini")))return local;
  try{string script=Path.Combine(root,"bin","launch.ps1");if(File.Exists(script)){var m=System.Text.RegularExpressions.Regex.Match(File.ReadAllText(script),@"(?m)^\s*\$env:LARP_DATA_DIR\s*=\s*'([^']+)'");if(m.Success&&File.Exists(Path.Combine(m.Groups[1].Value,"7952987A","settings.ini")))return m.Groups[1].Value;}}catch{}
  string user=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"larp","data");if(File.Exists(Path.Combine(user,"7952987A","settings.ini")))return user;
  return local;}}
 string Settings {get{return Path.Combine(DataDir,"7952987A","settings.ini");}}
 // Plain-words check of the selected Larp folder, shown on the first-session screen and in the status bar.
 string InstallNote(){
  string build=Updates.Installed(root);bool sousa=build.IndexOf("amd",StringComparison.OrdinalIgnoreCase)>=0;
  bool ownData=false;try{ownData=System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(Path.Combine(root,"bin","launch.ps1")),@"(?m)^\s*\$env:LARP_DATA_DIR\s*=");}catch{}
  string line="Larp installation: "+build+" in "+root+".";
  if(!sousa)line+=" This doesn't look like SousaTrashBin's AMD build. Install SousaTrashBin's AMD build (Updates page, or git.gtahub.st/sousanamain/larp/releases) for every option here to work.";
  else if(!ownData)line+=" This Larp saves its settings in "+Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"larp","data")+" instead of this folder; the launcher reads them from there.";
  return line;
 }
 TextBlock bannerUpdate;
 Border CreateHero(){
  var banner=(Border)XamlReader.Parse(Resource("Hero.xaml"));
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Banner.jpg")){
   var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
   banner.Background=new ImageBrush(bitmap){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Bottom};
  }
  bannerUpdate=(TextBlock)banner.FindName("BannerUpdate");bannerUpdate.Text="Current version: "+Updates.Installed(root).Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Skip(1).FirstOrDefault()+" · Not checked";
  var title=(System.Windows.Shapes.Path)banner.FindName("BannerTitle");
  var text=new FormattedText("RDNA 4  BUILD",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Impact"),62,Brushes.White);
  text.LineHeight=49;title.Data=text.BuildGeometry(new Point(0,0));return banner;
 }
 static string Resource(string name) {using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))return reader.ReadToEnd();}
 [STAThread] public static int Main(string[] args) {
  try {
   if(args.Contains("--self-test")){SelfTest();return 0;}
   var app=new Application(); var ui=new Launcher(); ui.Init(args);
   if(args.Contains("--preview")) {
    ui.window.Show();ui.window.UpdateLayout();
    var layout=new StringBuilder();foreach(string name in new[]{"Play","Save","Tabs","Status","WarmCard"}){var el=(FrameworkElement)ui.window.FindName(name);var pt=el.TransformToAncestor(ui.window).Transform(new Point());layout.AppendLine(name+" "+pt+" "+el.ActualWidth+"x"+el.ActualHeight+" "+el.Visibility);}File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-layout.txt"),layout.ToString());
    var image=new RenderTargetBitmap((int)ui.window.ActualWidth,(int)ui.window.ActualHeight,96,96,PixelFormats.Pbgra32);
    image.Render(ui.window);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
    using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview.png")))png.Save(f);
    ui.window.Close();return 0;
   }
   if(args.Contains("--first-run-flow-test"))ui.FirstRunFlowTest(args.Contains("--series-s-test")?"Series S":"Series X");
   if(args.Contains("--progress-test"))ui.ProgressIntegrationTest(args.Contains("--expect-failure"));
   if(args.Contains("--design-verification"))ui.DesignVerification();
   app.Run(ui.window);return 0;
  } catch(Exception ex) {if(args.Contains("--self-test")){Console.Error.WriteLine(ex);return 1;}MessageBox.Show(ex.Message,"SousaTrashBIN RDNA4 AMD");return 1;}
 }
 void Init(string[] args) {
  window=(Window)XamlReader.Parse(Resource("MainWindow.xaml"));window.SourceInitialized+=(sender,e)=>{try{int on=1;DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(window).Handle,20,ref on,4);}catch{}};rootBox=(TextBox)window.FindName("RootPath");
  using(var icon=Assembly.GetExecutingAssembly().GetManifestResourceStream("AppIcon.png")){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=icon;image.EndInit();image.Freeze();window.Icon=image;((System.Windows.Controls.Image)window.FindName("HeaderLogo")).Source=image;}
  warmCard=(Border)window.FindName("WarmCard");warmBar=(ProgressBar)window.FindName("WarmBar");warmStage=(TextBlock)window.FindName("WarmStage");warmDetail=(TextBlock)window.FindName("WarmDetail");warmElapsed=(TextBlock)window.FindName("WarmElapsed");warmLatest=(TextBlock)window.FindName("WarmLatest");warmOutput=(TextBox)window.FindName("WarmOutput");
  tabs=(TabControl)window.FindName("Tabs");status=(TextBlock)window.FindName("Status");badge=(TextBlock)window.FindName("Badge");
  save=(Button)window.FindName("Save");play=(Button)window.FindName("Play");
  ((Button)window.FindName("Browse")).Click+=(s,e)=>Guard(()=>{string picked=Config.PickFolder("Select your Larp folder (contains bin\\larp.exe)",rootBox.Text);if(picked!=null){rootBox.Text=picked;Load();}});
  ((Button)window.FindName("Reload")).Click+=(s,e)=>Guard(Load);save.Click+=(s,e)=>Guard(Save);play.Click+=(s,e)=>Guard(Launch);
  rootBox.Text=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
  int index=Array.IndexOf(args,"--root");if(index>=0&&index+1<args.Length)rootBox.Text=args[index+1];
  rootBox.Text=Config.ResolveRoot(rootBox.Text);
  if(index<0&&!File.Exists(Path.Combine(rootBox.Text,"bin","larp.exe"))&&Directory.Exists(@"D:\GTA 6\Larp"))rootBox.Text=@"D:\GTA 6\Larp";
  try{Load();}catch(Exception ex){FirstTimeScreen(ex.Message);}
  int tabIndex=Array.IndexOf(args,"--tab");int selected;if(tabIndex>=0&&tabIndex+1<args.Length&&int.TryParse(args[tabIndex+1],out selected)&&selected>=0&&selected<tabs.Items.Count)tabs.SelectedIndex=selected;
  InitReferenceDesign();InitUpdateChecks(args);
  if(args.Contains("--demo-progress")){BeginWarm(false);ReceiveWarm("prewarm: 1250/5000 pipelines (250 compiled, 1000 cached, 3750 waiting)");}
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};timer.Tick+=(s,e)=>Refresh();timer.Start();
 }
 void Guard(Action action){try{action();}catch(Exception ex){status.Text=ex.Message;MessageBox.Show(window,ex.Message,"SousaTrashBIN RDNA4 AMD",MessageBoxButton.OK,MessageBoxImage.Warning);}}
 bool Running(){foreach(var p in Process.GetProcessesByName("larp")){using(p){try{if(string.Equals(p.MainModule.FileName,Path.Combine(root,"bin","larp.exe"),StringComparison.OrdinalIgnoreCase))return true;}catch{return true;}}}return false;}
 void RequireIdle(){if(!loadedConfiguration)throw new Exception("Load a valid Larp installation first.");if(!string.Equals(Path.GetFullPath(rootBox.Text.Trim().Trim('"')),root,StringComparison.OrdinalIgnoreCase))throw new Exception("Click Load after changing the Larp folder.");if(busy||Running())throw new Exception("Close the game or wait for cache warming before saving or launching.");}
 // Header status pill: green and glowing while the game runs, violet otherwise.
 bool? badgeRunning;
 void PaintBadge(bool running){
  if(badgeRunning==running)return;badgeRunning=running;
  var pill=window.FindName("BadgePill") as Border;var dot=window.FindName("BadgeDot") as System.Windows.Shapes.Ellipse;var ring=window.FindName("BadgeRing") as System.Windows.Shapes.Ellipse;if(pill==null||dot==null)return;
  var A=System.Windows.Media.Animation.RepeatBehavior.Forever;var fade=new Duration(TimeSpan.FromMilliseconds(450));
  Color c=running?Color.FromRgb(74,222,128):Color.FromRgb(201,166,255);
  Func<Color,SolidColorBrush> anim=to=>{var br=new SolidColorBrush(to);return br;};
  // colours ease over instead of snapping
  Action<Brush,Color,Action<SolidColorBrush>> tween=(old,to,set)=>{var from=(old as SolidColorBrush)!=null?((SolidColorBrush)old).Color:to;var br=new SolidColorBrush(from);set(br);br.BeginAnimation(SolidColorBrush.ColorProperty,new System.Windows.Media.Animation.ColorAnimation(to,fade));};
  tween(dot.Fill,c,b=>dot.Fill=b);
  tween(pill.Background,running?Color.FromArgb(72,22,101,52):Color.FromArgb(64,42,20,80),b=>pill.Background=b);
  tween(pill.BorderBrush,Color.FromArgb(running?(byte)200:(byte)168,c.R,c.G,c.B),b=>pill.BorderBrush=b);
  tween(badge.Foreground,running?Color.FromRgb(187,247,208):Color.FromRgb(230,218,255),b=>badge.Foreground=b);
  var glow=dot.Effect as System.Windows.Media.Effects.DropShadowEffect;if(glow!=null){glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.ColorProperty,new System.Windows.Media.Animation.ColorAnimation(c,fade));}
  if(running){
   // breathing dot
   dot.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(1,0.55,new Duration(TimeSpan.FromSeconds(1.1))){AutoReverse=true,RepeatBehavior=A});
   // radar ping ring
   if(ring!=null){var sc=(ScaleTransform)ring.RenderTransform;var grow=new System.Windows.Media.Animation.DoubleAnimation(1,3.2,new Duration(TimeSpan.FromSeconds(1.6))){RepeatBehavior=A,EasingFunction=new System.Windows.Media.Animation.QuadraticEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut}};
    sc.BeginAnimation(ScaleTransform.ScaleXProperty,grow);sc.BeginAnimation(ScaleTransform.ScaleYProperty,grow);ring.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(0.9,0,new Duration(TimeSpan.FromSeconds(1.6))){RepeatBehavior=A});}
   // soft outer glow that breathes with the dot
   var halo=new System.Windows.Media.Effects.DropShadowEffect{Color=c,BlurRadius=18,ShadowDepth=0,Opacity=0.25};pill.Effect=halo;halo.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(0.15,0.6,new Duration(TimeSpan.FromSeconds(1.1))){AutoReverse=true,RepeatBehavior=A});
  }else{
   dot.BeginAnimation(UIElement.OpacityProperty,null);dot.Opacity=1;pill.Effect=null;
   if(ring!=null){var sc=(ScaleTransform)ring.RenderTransform;sc.BeginAnimation(ScaleTransform.ScaleXProperty,null);sc.BeginAnimation(ScaleTransform.ScaleYProperty,null);ring.BeginAnimation(UIElement.OpacityProperty,null);ring.Opacity=0;}
  }
 }
 void Refresh(){rootBox.IsReadOnly=busy;((Button)window.FindName("Browse")).IsEnabled=((Button)window.FindName("Reload")).IsEnabled=!busy;if(warmProgress!=null)RenderWarm();if(root==null)return;bool running=Running();badge.Text=running?"IN GAME":busy?"WORKING":loadedConfiguration?"READY":firstRunMode?"FIRST RUN":"SETUP";PaintBadge(running);save.IsEnabled=loadedConfiguration&&!busy&&!running;play.IsEnabled=(loadedConfiguration||(firstRunMode&&firstGamePath!=null&&ValidGame(firstGamePath.Text)))&&!busy&&!running;}
 Expander SetupGuide(bool expanded){
  var steps=new StackPanel{Margin=new Thickness(0,14,0,0)};
  string[] text={
   "1. Download and extract the FULL Windows package from SousaTrashBin’s official releases page. This launcher does not include Larp or the game.",
   "2. Put SousaTrashBIN RDNA4 AMD.exe in that Larp folder, beside series-x.cmd. Launcher Location accepts this Larp folder or its bin folder containing larp.exe—not the separate game-files folder.",
   "3. If this is a new installation, select Series S or Series X and choose game_scarlett_master.exe (or game.exe) on the First session page. Press PLAY to launch directly; Larp creates its configuration automatically.",
   "4. In this launcher, Browse to your Larp folder or its bin folder and click Load. Use Select game executable under First Time Setup if you need to change the game location.",
   "5. Choose Display & FSR settings and a console profile. Click Save changes, then PLAY. Close the game before changing settings or warming the cache.",
   "6. Tools warms recorded pipelines; a shader scan shows an activity bar until Larp reports totals. Updates offers verified downloads and optional installation. Saves opens the save storage for this installation."
  };
  foreach(string step in text)steps.Children.Add(new TextBlock{Text=step,TextWrapping=TextWrapping.Wrap,FontSize=15,LineHeight=24,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),Margin=new Thickness(0,0,0,16)});
  ButtonRow(steps,"Open SousaTrashBin releases",()=>Process.Start(Updates.Page));
  return new Expander{Header="First-time setup — start here",IsExpanded=expanded,Foreground=Brushes.White,Content=steps,Margin=new Thickness(0,0,0,20)};
 }
 void FirstTimeScreen(string reason){firstRunMode=false;loadedConfiguration=false;tabs.Items.Clear();fields.Clear();warmWidgets.Clear();var setup=Page("Setup","Choose your Larp installation above. Follow these steps if this is your first time.");setup.Children.Add(SetupGuide(true));status.Text=reason;Refresh();}
 StackPanel Page(string title,string description){var panel=new StackPanel{Margin=new Thickness(24)};panel.Children.Add(new TextBlock{Text=title,FontSize=28,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8)});panel.Children.Add(new TextBlock{Text=description,TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),Margin=new Thickness(0,0,0,22)});string[] icons={"\uE80F","\uE7F4","\uE790","\uE7FC","\uE713","\uE9CE","\uE90F","\uE895","\uE74E","\uE7FC"};
  var nav=new StackPanel{Orientation=Orientation.Horizontal};nav.Children.Add(new TextBlock{Text=title=="First Time Setup"?"\uE73E":icons[Math.Min(Math.Max(0,tabs.Items.Count-(tabs.Items.Count>1?1:0)),icons.Length-1)],FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=15,Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Center});nav.Children.Add(new TextBlock{Text=title=="Play"?"Home":title,FontSize=14,VerticalAlignment=VerticalAlignment.Center});
  var tab=new TabItem{Header=nav,Tag=title,Content=new ScrollViewer{Content=panel,Background=title=="Play"?Brushes.Transparent:new SolidColorBrush(Color.FromArgb(240,28,14,42)),VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};tabs.Items.Add(tab);return panel;}
 ComboBox Row(StackPanel parent,string label,string description,IEnumerable<string> values,string current) {
  var help=new Dictionary<string,string>{{"Resolution","Choose the output size. Higher resolutions use more GPU power."},{"Upscaler","Reconstruct a sharper image from a lower render resolution."},{"Upscaler mode","Choose your balance between image quality and performance."},{"Upscaler sharpening","Adjust how sharp the reconstructed image looks."},{"Frame generation","Generate extra frames between rendered frames."},{"Frame generator","Choose which frame-generation backend to use."},{"AMD Anti-Lag 2","Reduce input latency on AMD. Pauses while frame generation runs."},{"NVIDIA Reflex","Reduce input latency on supported NVIDIA graphics cards."},{"HUD placement","Choose where the HUD sits on your display."},{"HUD scale","Adjust the size of the in-game HUD."}};
  string fullDescription=description;if(help.ContainsKey(label))description=help[label];
  var grid=new Grid{Margin=new Thickness(0,0,0,15),ToolTip=fullDescription};grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(210)});
  var left=new StackPanel{Margin=new Thickness(0,0,20,0)};left.Children.Add(new TextBlock{Text=label,FontWeight=FontWeights.SemiBold,FontSize=14});left.Children.Add(new TextBlock{Text=description,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),TextWrapping=TextWrapping.Wrap,FontSize=14,Margin=new Thickness(0,4,0,0)});grid.Children.Add(left);
  var options=values.ToList();if(!options.Contains(current))options.Add(current);
  var box=new ComboBox{ItemsSource=options,SelectedItem=current,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(box,1);grid.Children.Add(box);grid.Margin=new Thickness(0);
  parent.Children.Add(new Border{Child=grid,Padding=new Thickness(16),Margin=new Thickness(0,0,0,10),CornerRadius=new CornerRadius(12),Background=new SolidColorBrush(Color.FromArgb(220,48,15,66)),BorderBrush=new SolidColorBrush(Color.FromRgb(43,37,55)),BorderThickness=new Thickness(1)});return box;
 }
 StackPanel ToolCard(Panel grid,string title,string subtitle){var inner=new StackPanel();inner.Children.Add(new TextBlock{Text=title,FontSize=15,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White});inner.Children.Add(new TextBlock{Text=subtitle,FontSize=11.5,Opacity=0.75,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,1,0,10)});var card=Glass(inner);card.VerticalAlignment=VerticalAlignment.Stretch;grid.Children.Add(card);return inner;}
 void ToolButton(StackPanel parent,string label,Action action){var b=new Button{Content=label,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Left,FontSize=12.5,Padding=new Thickness(14,7,14,7),Margin=new Thickness(0,0,0,6)};b.Click+=(s,e)=>Guard(action);parent.Children.Add(b);}
 void ButtonRow(StackPanel parent,string label,Action action){var b=new Button{Content=label,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12)};b.Click+=(s,e)=>Guard(action);parent.Children.Add(b);}
 StackPanel Branch(StackPanel page,string key,Dictionary<string,StackPanel> made){
  string k=key.ToLowerInvariant(),name=
   k.Contains("shadow")?"Shadows":
   k.Contains("reflect")||k.Contains("water")||k.Contains("mirror")||k.Contains("ssr")||k.StartsWith("rt_")||k.Contains("bvh")?"Reflections, Water & Ray Tracing":
   k.Contains("texture")||k.Contains("decoration")||k.Contains("mip")?"Textures":
   k.Contains("light")||k.Contains("volumetric")||k.Contains("illumination")||k.Contains("timecycle")||k.Contains("lens")||k.Contains("exposure")||k.Contains("gamma")?"Lighting & Atmosphere":
   k.Contains("lod")||k.Contains("distance")||k.Contains("tree")||k.Contains("grass")||k.Contains("imposter")||k.Contains("cull")||k.Contains("vehicle")||k.Contains("people")||k.Contains("hair")||k.Contains("fur")?"Detail & Draw Distance":
   k.Contains("blur")||k.Contains("taa")||k.Contains("sharpen")||k.Contains("scaling")||k.Contains("sync")||k.Contains("particle")||k.Contains("decal")||k.Contains("tessellation")||k.Contains("pom")||k.Contains("vrs")||k.Contains("msaa")?"Image & Effects":"Other";
  string id=page.GetHashCode()+"/"+name;
  StackPanel g;if(!made.TryGetValue(id,out g)){g=Group(page,name,false);made[id]=g;}
  return g;
 }
 // A settings section as a glass card with a clickable header that slides its rows open and shut.
 StackPanel Group(StackPanel parent,string title,bool expanded){
  var inner=new StackPanel{Margin=new Thickness(0,10,0,0)};var clip=new Border{Child=inner,ClipToBounds=true};
  var chevron=new TextBlock{Text="\uE76C",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=12,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0),RenderTransformOrigin=new Point(0.5,0.5),RenderTransform=new RotateTransform(expanded?90:0),Foreground=new SolidColorBrush(Color.FromRgb(255,190,230))};
  var head=new DockPanel{Background=Brushes.Transparent,Cursor=System.Windows.Input.Cursors.Hand};head.Children.Add(chevron);head.Children.Add(new TextBlock{Text=title,FontSize=15.5,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});
  var body=new StackPanel();body.Children.Add(head);body.Children.Add(clip);
  if(!expanded){clip.Height=0;clip.Opacity=0;}
  bool open=expanded;
  head.MouseLeftButtonUp+=(s,e)=>{open=!open;var ease=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut};var dur=new Duration(TimeSpan.FromMilliseconds(280));
   inner.Measure(new Size(clip.ActualWidth>0?clip.ActualWidth:600,double.PositiveInfinity));double full=inner.DesiredSize.Height,from=clip.ActualHeight;
   clip.BeginAnimation(FrameworkElement.HeightProperty,null);clip.Height=from;var h=new System.Windows.Media.Animation.DoubleAnimation(from,open?full:0,dur){EasingFunction=ease};
   if(open)h.Completed+=(s2,e2)=>{if(open){clip.BeginAnimation(FrameworkElement.HeightProperty,null);clip.Height=double.NaN;}};
   clip.BeginAnimation(FrameworkElement.HeightProperty,h);clip.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(open?1:0,dur){EasingFunction=ease});
   chevron.RenderTransform.BeginAnimation(RotateTransform.AngleProperty,new System.Windows.Media.Animation.DoubleAnimation(open?90:0,dur){EasingFunction=ease});};
  var card=Glass(body);card.Margin=new Thickness(0,0,0,10);parent.Children.Add(card);return inner;
 }
 // Wraps the loose rows and buttons of every page (all but Home) into the same glass cards the Tools page uses.
 void CardifyPages(){
  foreach(var tab in tabs.Items.Cast<TabItem>()){
   if((tab.Tag as string)=="Play")continue;var sv=tab.Content as ScrollViewer;var page=sv==null?null:sv.Content as StackPanel;if(page==null||page.Children.Count<3)continue;
   var kids=page.Children.Cast<UIElement>().Skip(2).ToList();var keep=new List<UIElement>();StackPanel run=null;
   foreach(var k in kids)page.Children.Remove(k);
   Func<UIElement,bool> isCard=k=>k is Border||(k is Panel&&((Panel)k).Children.Cast<object>().Any(c=>c is Border))||k is Expander;
   foreach(var k in kids){if(isCard(k)){run=null;keep.Add(k);}else{if(run==null){run=new StackPanel();var card=Glass(run);card.Margin=new Thickness(0,0,0,10);keep.Add(card);}run.Children.Add(k);}}
   foreach(var k in keep)page.Children.Add(k);
  }
 }
 void Load(){
  if(busy)throw new Exception("Wait for the current task to finish.");
  firstRunMode=false;loadedConfiguration=false;save.IsEnabled=play.IsEnabled=false;((ContentControl)window.FindName("IntroHost")).Content=null;bannerUpdate=null;
  root=Config.ResolveRoot(rootBox.Text);rootBox.Text=root;Updates.Tidy(root);Config.BackupRoot=Path.Combine(root,Updates.Home,"Backups","config");
  if(!File.Exists(Path.Combine(root,"bin","larp.exe")))throw new Exception("Select the Larp folder containing bin\\larp.exe.");
  if(!File.Exists(Path.Combine(root,"bin","launch.ps1")))throw new Exception("Missing bin\\launch.ps1.");
  if(!File.Exists(Settings)){PrepareFirstRun();return;}
  tabs.Items.Clear();fields.Clear(); var ini=Config.Read(Settings);var options=Config.Read(Path.Combine(root,"options.ini"));
  string launch=File.ReadAllText(Path.Combine(root,"bin","launch.ps1"));launchEnv.Clear();
  foreach(Match m in Regex.Matches(launch,@"(?m)^\s*\$env:(LARP_\w+)\s*=\s*'([^']*)'"))launchEnv[m.Groups[1].Value]=m.Groups[2].Value;
  var home=Page("Play","Everything for your next session, in one place.");
  home.Children.Clear();
  var profile=Config.Read(Updates.State(root,"dashboard.ini"));
  BuildReferenceDashboard(home,ini,profile);
  var warmPanel=BuildWarmCard();
  var ultimatePanel=new StackPanel{VerticalAlignment=VerticalAlignment.Center};AddUltimateOption(ultimatePanel);
  var rrPanel=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  bool rrOn=launchEnv.ContainsKey("LARP_FSR_RR")&&launchEnv["LARP_FSR_RR"]=="1";
  var rrBox=new CheckBox{Content="AMD FSR Ray Regeneration",IsChecked=rrOn,FontSize=14,Margin=new Thickness(0,0,0,6)};
  rrPanel.Children.Add(rrBox);
  rrPanel.Children.Add(new TextBlock{Text="Sharper reflections on cars, glass and wet roads (AMD AI, RX 9000). Experimental - untick if it crashes. Default: off. Saves instantly, applies next launch.",TextWrapping=TextWrapping.Wrap,FontSize=12,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240))});
  RoutedEventHandler rrChanged=(s2,e2)=>Guard(()=>{RequireIdle();string script=Path.Combine(root,"bin","launch.ps1");string v=rrBox.IsChecked==true?"1":"0";Config.Write(script,Config.Env(File.ReadAllText(script),"LARP_FSR_RR",v));launchEnv["LARP_FSR_RR"]=v;var f=fields.FirstOrDefault(x=>x.Key=="LARP_FSR_RR");if(f!=null){f.Initial=v;f.Box.SelectedItem=v;}status.Text="Ray Regeneration "+(v=="1"?"on":"off")+" - applies on the next launch.";});
  rrBox.Checked+=rrChanged;rrBox.Unchecked+=rrChanged;
  var rrSettings=new StackPanel{Margin=new Thickness(0,4,0,0)};
  var rrClip=new Border{Child=rrSettings,Height=0,ClipToBounds=true,Opacity=0};
  var rrToggle=new TextBlock{Text="▸  Settings (click to open)",FontSize=12.5,FontWeight=FontWeights.SemiBold,Cursor=System.Windows.Input.Cursors.Hand,Margin=new Thickness(0,8,0,0),Foreground=new SolidColorBrush(Color.FromRgb(255,190,230))};
  bool rrOpen=false;
  rrToggle.MouseLeftButtonUp+=(s4,e4)=>{rrOpen=!rrOpen;rrToggle.Text=rrOpen?"▾  Settings (click to close)":"▸  Settings (click to open)";
   rrSettings.Measure(new Size(rrClip.ActualWidth>0?rrClip.ActualWidth:300,double.PositiveInfinity));double full=rrSettings.DesiredSize.Height;double from=rrClip.ActualHeight;
   var ease=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut};var dur=new Duration(TimeSpan.FromMilliseconds(260));
   var h=new System.Windows.Media.Animation.DoubleAnimation(from,rrOpen?full:0,dur){EasingFunction=ease};
   if(rrOpen)h.Completed+=(s5,e5)=>{if(rrOpen){rrClip.BeginAnimation(FrameworkElement.HeightProperty,null);rrClip.Height=double.NaN;}};
   else{rrClip.BeginAnimation(FrameworkElement.HeightProperty,null);rrClip.Height=from;}
   rrClip.BeginAnimation(FrameworkElement.HeightProperty,h);
   rrClip.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(rrOpen?1:0,dur){EasingFunction=ease});};
  rrPanel.Children.Add(rrToggle);rrPanel.Children.Add(rrClip);
  Action<string,string,string[],string,Action<string>> quick=(label,current,choices,tip,write)=>{var row=new DockPanel{Margin=new Thickness(0,6,0,0)};var lbl=new TextBlock{Text=label,FontSize=12.5,Width=130,VerticalAlignment=VerticalAlignment.Center,ToolTip=tip};row.Children.Add(lbl);var cb=new ComboBox{ItemsSource=choices,SelectedItem=choices.Contains(current)?current:choices[0],MinHeight=28,FontSize=12,ToolTip=tip};cb.SelectionChanged+=(s3,e3)=>Guard(()=>{RequireIdle();write((string)cb.SelectedItem);});row.Children.Add(cb);rrSettings.Children.Add(row);rrSettings.Children.Add(new TextBlock{Text=tip,TextWrapping=TextWrapping.Wrap,FontSize=11.5,Opacity=0.8,Margin=new Thickness(0,2,0,0)});};
  Action<string,string> syncField=(key,v)=>{var f=fields.FirstOrDefault(x=>x.Key==key);if(f!=null){f.Initial=v;f.Box.SelectedItem=v;}};
  string scaleNow=options.ContainsKey("/upscaler_scale")?options["/upscaler_scale"]:"default";
  quick("Render scale",scaleNow,new[]{"default","1.0","0.77","0.667"},"How big the game draws the picture before FSR stretches it to your screen. Reflections and shadows are drawn at this size too, so it decides how sharp they are. 1.0 = full size: sharpest, slowest. 0.77 = good balance. 0.667 = Quality mode (blurrier reflections). Default: default (follows the Upscaler mode).",v=>{string op=Path.Combine(root,"options.ini");Config.Write(op,Config.Patch(File.Exists(op)?File.ReadAllText(op):"",new Dictionary<string,string>{{"/upscaler_scale",v}}));syncField("/upscaler_scale",v);status.Text="Render scale "+v+" - applies on the next launch.";});
  string stabNow=launchEnv.ContainsKey("LARP_FSR_RR_STABILITY")?launchEnv["LARP_FSR_RR_STABILITY"]:"0.5";
  quick("Motion stability",stabNow,new[]{"0","0.25","0.5","0.75","1"},"How reflections behave while you move. Lower = no ghost trail but blurry in motion. Higher = sharp but they lag behind the camera. Default: 0.5.",v=>{string script=Path.Combine(root,"bin","launch.ps1");Config.Write(script,Config.Env(File.ReadAllText(script),"LARP_FSR_RR_STABILITY",v));launchEnv["LARP_FSR_RR_STABILITY"]=v;syncField("LARP_FSR_RR_STABILITY",v);status.Text="Motion stability "+v+" - applies on the next launch.";});
  string roughNow=launchEnv.ContainsKey("LARP_FSR_RR_ROUGH_SCALE")?launchEnv["LARP_FSR_RR_ROUGH_SCALE"]:"0.5";
  quick("Glossy filter width",roughNow,new[]{"0.1","0.25","0.5","0.75","1"},"How much the denoiser smooths shiny surfaces (car paint, glass). Lower = sharper, more detailed reflections but a bit grainier. Higher = smoother but softer. Default: 0.5.",v=>{string script=Path.Combine(root,"bin","launch.ps1");Config.Write(script,Config.Env(File.ReadAllText(script),"LARP_FSR_RR_ROUGH_SCALE",v));launchEnv["LARP_FSR_RR_ROUGH_SCALE"]=v;syncField("LARP_FSR_RR_ROUGH_SCALE",v);status.Text="Glossy filter width "+v+" - applies on the next launch.";});
  var bottomRow=new Grid();for(int c=0;c<3;c++)bottomRow.ColumnDefinitions.Add(new ColumnDefinition());
  var cardA=Glass(ultimatePanel);var cardB=Glass(rrPanel);var cardC=Glass(warmPanel);int col=0;
  foreach(var card in new[]{cardA,cardB,cardC}){card.VerticalAlignment=VerticalAlignment.Top;Grid.SetColumn(card,col++);bottomRow.Children.Add(card);}
  // the side cards match the RR card's closed height, and keep it while its settings open
  cardB.Loaded+=(s6,e6)=>{double h0=Math.Max(cardB.ActualHeight,Math.Max(cardA.ActualHeight,cardC.ActualHeight));cardA.Height=h0;cardC.Height=h0;cardB.MinHeight=h0;};home.Children.Add(bottomRow);
  var setupPage=Page("First Time Setup","Connect your game and review the first-time instructions.");
  setupPage.Children.Add(SetupGuide(true));
  ButtonRow(setupPage,"Select game executable",()=>{RequireIdle();using(var dialog=new System.Windows.Forms.OpenFileDialog{Filter="Game executable|game_scarlett_master.exe;game.exe",Title="Locate your existing game executable"}){if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK){Config.Write(Path.Combine(root,"game-dir.txt"),Path.GetDirectoryName(dialog.FileName)+Environment.NewLine);status.Text="Game folder updated.";}}});
  var display=Page("Display & FSR","Output, upscaling, frame generation and image settings. FSR supports 2x; MVFG and XeSS's own frame generation support up to 4x.");
  var basicGroup=Group(display,"Basic Settings",true);
  var advancedGroup=Group(display,"Advanced Settings",false);
  var fsrGroup=Group(display,"AMD FSR",false);
  var rrGroup=Group(display,"AMD FSR Ray Regeneration (RX 9000, experimental)",false);
  var hudGroup=Group(display,"HUD Settings",false);
  var xessGroup=Group(display,"Intel XESS",false);
  var exposureSlot=new StackPanel();
  var basicKeys=new HashSet<string>(new[]{"resolution","upscaler"});var fsrKeys=new HashSet<string>(new[]{"upscaler_mode","upscaler_sharpening"});var hudKeys=new HashSet<string>(new[]{"hud_scale","hud_placement"});
  var advancedKeys=new HashSet<string>(new[]{"frame_generation","frame_generator","antilag2"});
  var graphics=Page("Graphics","Options Larp exposes on its Picture page. Select default to let the game choose.");
  var controls=Page("Controls","Input and prompt settings. Custom keyboard bindings can be edited in controls.ini.");
  var runtime=Page("Runtime","Changes here are applied to launch.ps1 and options.ini with backups. Your other launcher switches are preserved.");
  var advanced=Page("Experimental","These are the same untested engine settings exposed by Larp's Untested page. The game may reject or override them. Changes require a relaunch from this launcher.");
  var displayKeys=new HashSet<string>(new[]{"resolution","upscaler","upscaler_mode","upscaler_sharpening","frame_generation","frame_generator","reflex","antilag2","exposure","hud_scale","hud_placement"});
  var branches=new Dictionary<string,StackPanel>();
  foreach(var el in XDocument.Parse(Resource("settings.xml")).Root.Elements("setting")) {
   string key=(string)el.Attribute("key"),section=(string)el.Attribute("section"),full=section+"/"+key;
   if(key=="frame_rate"||key=="reflex"||section=="layer")continue;
   StackPanel page=section=="untested"?Branch(advanced,key,branches):section=="controls"?controls:key=="exposure"?exposureSlot:basicKeys.Contains(key)?basicGroup:fsrKeys.Contains(key)?fsrGroup:hudKeys.Contains(key)?hudGroup:advancedKeys.Contains(key)?advancedGroup:displayKeys.Contains(key)?display:Branch(graphics,key,branches);
   string current=ini.ContainsKey(full)?ini[full]:"default";
   var box=Row(page,(string)el.Attribute("label"),(string)el.Attribute("description"),el.Elements("choice").Select(x=>x.Value),current);
   fields.Add(new Field{Key=full,Initial=current,Box=box});
   if(full=="picture/upscaler")box.SelectionChanged+=async(s,e)=>{if((string)box.SelectedItem=="xess")await PromptXessInstallIfMissing();};
  }
  AddRuntime(runtime,"Pipeline wait budget (ms)","Limits eligible pipeline waits; not a global frame-time cap. 0 keeps Larp's default waiting behavior.","LARP_PIPELINE_WAIT_MS",new[]{"0","4","8","12","16","33","50"},"0");
  AddRuntime(basicGroup,"Window mode","Borderless fills your desktop display; windowed keeps a normal window.","LARP_DISPLAY_MODE",new[]{"borderless","windowed"},"windowed");
  AddRuntime(advancedGroup,"Native output size (forces the Resolution above)","Only touch this if your Resolution choice above isn't actually changing anything in-game. By default Windows tells the game what size to render at, and your Resolution pick gets silently ignored if Windows disagrees (common after a reboot). Pick your real resolution here to force it. 'auto' = leave this alone, go back to the old behavior.","LARP_NATIVE_OUTPUT",new[]{"auto","3840x2160","3440x1440","2560x1440","1920x1080","1664x936","1280x720"},"auto");
  AddOption(fsrGroup,"Render scale override","What it does: sets how big the game draws each frame before FSR stretches it to your screen. 1.0 = full resolution (e.g. 2560x1440): sharpest picture, sharpest reflections and shadows, but the lowest FPS. 0.77 = a good middle ground. 0.667 = same as Quality mode (at 1440p that is only 1920x1088). Lower = more FPS but softer. Why it matters: the game draws reflections and some shadows at this lower size, so a low render scale makes them blurry or jagged even if the rest looks fine. Works together with Ray Regeneration below: RR cleans up reflections, but it can only work with the detail it is given, so RR + 1.0 (or 0.77) looks best. default = follow the Upscaler mode above.","upscaler_scale",new[]{"default","1.0","0.77","0.667","0.58","0.5"},options,"default");
  AddRuntime(fsrGroup,"FSR frame generation version","4.0.2 = newest, cleanest (default). 3.1.6 = older and softer in motion, but it has the fixes for smearing behind your car and at screen edges.","LARP_FSR_FG_VERSION",new[]{"4.0.2","3.1.6"},"4.0.2");
  advancedGroup.Children.Add(exposureSlot);
  AddRuntime(controls,"Button prompts","Keyboard, Xbox, PlayStation, or automatic prompts.","LARP_PROMPTS",new[]{"auto","keys","xbox","playstation"},"auto");
  AddRuntime(controls,"Input mode","Auto allows controller and keyboard; pad selects the controller path.","LARP_CONTROLS",new[]{"auto","mnk","pad"},"auto");
  AddRuntime(runtime,"Show performance overlay at startup","F9 can still toggle the overlay during play.","LARP_PERF_OVERLAY",new[]{"0","1"},"0");
  AddOption(basicGroup,"Frame cap","This package's launch script accepts 30, 40 or 60 and overrides settings.ini.","frame_rate",new[]{"30","40","60"},options,"60");
  runtime.Children.Add(new TextBlock{Text="Streaming budget: leave on default. The engine only accepts a value BELOW the game's own budget (about 6236 MB), so anything higher does nothing. Lower it (e.g. 4000-5000) only on an 8 GB card that runs out of VRAM.",Foreground=new SolidColorBrush(Color.FromRgb(200,185,215)),TextWrapping=TextWrapping.Wrap,FontSize=13,FontStyle=FontStyles.Italic,Margin=new Thickness(0,0,0,10)});
  AddOption(runtime,"Streaming budget (MB)","Default uses the game's own budget. Lower budgets can reduce texture quality.","stream_budget",new[]{"default","3000","4000","5000","6000"},options,"default");
  ButtonRow(controls,"Open keyboard bindings",()=>OpenFile(Path.Combine(root,"controls.ini")));
  var tools=Page("Tools","Warm the existing cache, inspect logs, or open configuration folders. Cache warming does not discover every pipeline in the world.");
  tools.Children.Add(Glass(BuildWarmCard()));
  var toolGrid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,6,0,0)};tools.Children.Add(toolGrid);
  var cacheTools=ToolCard(toolGrid,"⚡  Cache","Warm-up options and the shader cache.");
  var fileTools=ToolCard(toolGrid,"📂  Files & Logs","Saves, settings and game logs.");
  var launcherTools=ToolCard(toolGrid,"🧹  Launcher","Backups, downloads and launcher state.");
  ToolButton(cacheTools,"Warm recorded pipelines",()=>Warm(false));
  ToolButton(cacheTools,"Scan shaders + warm pipelines",()=>Warm(true));
  cacheTools.Children.Add(new TextBlock{Text="Scan reads your game folder for every shader; recorded warm-up only redoes what you have played.",TextWrapping=TextWrapping.Wrap,FontSize=11,Opacity=0.7,Margin=new Thickness(0,4,0,0)});
  ToolButton(cacheTools,"Open cache folder",()=>OpenFolder("cache"));ToolButton(fileTools,"Open save storage",()=>OpenFolder(Path.Combine(DataDir,"7952987A","storage")));
  ToolButton(fileTools,"Open logs folder",()=>OpenFolder("logs"));
  ToolButton(launcherTools,"Open launcher folder",()=>{Updates.HomeDir(root,"Backups");OpenFolder(Updates.Home);});
  ToolButton(launcherTools,"Delete launcher backups",()=>{RequireIdle();string dir=Path.Combine(root,Updates.Home,"Backups");if(!Directory.Exists(dir)||Directory.GetFileSystemEntries(dir).Length==0){MessageBox.Show(window,"There are no backups to delete.","Delete backups");return;}long bytes=new DirectoryInfo(dir).GetFiles("*",SearchOption.AllDirectories).Sum(f=>f.Length);if(MessageBox.Show(window,"Permanently delete every backup in "+dir+" ("+(bytes/1048576.0).ToString("0.0")+" MB)? Your game, saves, settings and shader cache are not touched. This can't be undone.","Delete backups",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;Directory.Delete(dir,true);Directory.CreateDirectory(dir);status.Text="Backups deleted ("+(bytes/1048576.0).ToString("0.0")+" MB freed).";});ToolButton(fileTools,"Open settings.ini",()=>OpenFile(Settings));
  rrGroup.Children.Add(new TextBlock{Text="What it does: replaces the game's own reflection clean-up with AMD's AI denoiser, so reflections on car paint, glass and wet roads come out sharper and less noisy. RX 9000 cards only. Tip: RR works on the reflections at the game's render size, so pair it with a higher Render scale override (1.0 or 0.77, in AMD FSR above) for the best result. At low render scale, reflections stay soft even with RR on, which is why some people 'can't see the difference'. Still being tuned by Sousa: in motion reflections can trail a little or go soft (see Motion stability). Turn it off again if something looks wrong.",Foreground=new SolidColorBrush(Color.FromRgb(200,185,215)),TextWrapping=TextWrapping.Wrap,FontSize=13,Margin=new Thickness(0,0,0,10)});
  AddRuntime(rrGroup,"Ray Regeneration","1 = on, 0 = off (game's own reflections).","LARP_FSR_RR",new[]{"0","1"},"0");
  AddRuntime(rrGroup,"Motion stability","0 = no trailing but blurry while moving, 1 = sharp but lags behind the camera. 0.5 is the middle.","LARP_FSR_RR_STABILITY",new[]{"0","0.25","0.5","0.75","1"},"0.5");
  AddRuntime(rrGroup,"Glossy filter width","Lower = sharper reflections on glossy paint and glass (more noise); higher = smoother.","LARP_FSR_RR_ROUGH_SCALE",new[]{"0.1","0.25","0.5","0.75","1"},"0.5");
  AddRuntime(rrGroup,"Sharper denoiser","1 = Sousa's sharper defaults, 0 = AMD's.","LARP_FSR_RR_SHARP",new[]{"0","1"},"1");
  AddRuntime(rrGroup,"Side-by-side compare","1 = game's reflections on the left half, Ray Regeneration on the right. For testing only.","LARP_FSR_RR_SPLIT",new[]{"0","1"},"0");
  xessGroup.Children.Add(new TextBlock{Text="How to use XeSS: in Basic Settings set Upscaler = xess. For XeSS frame generation, in Advanced Settings set Frame generator = xess and Frame generation = 2x (smoothest/cleanest), 3x or 4x. The XeSS files already ship with Sousa's build 4 - nothing to install.",Foreground=new SolidColorBrush(Color.FromRgb(200,185,215)),TextWrapping=TextWrapping.Wrap,FontSize=13,Margin=new Thickness(0,0,0,10)});
  AddXessOption(xessGroup);
  ButtonRow(xessGroup,"Open XeSS DLL folder",()=>{Directory.CreateDirectory(Path.Combine(root,"bin","xess"));OpenFolder(Path.Combine("bin","xess"));});
  ToolButton(fileTools,"Show active FSR log lines",()=>{var log=Path.Combine(root,"logs","play.log.err");if(!File.Exists(log))log=Path.Combine(root,"logs","play.log");var lines=File.ReadAllLines(log).Where(l=>l.Contains("FSR:")||l.Contains("context made")||l.Contains("FSR at the start")).ToArray();MessageBox.Show(window,lines.Length==0?"No matching runtime lines yet.":string.Join("\n",lines.Skip(Math.Max(0,lines.Length-10))),"FSR runtime log");});
  FeaturePages();CardifyPages();
  loadedConfiguration=true;tabs.SelectedIndex=0;status.Text="Loaded current settings. Save changes before launching.";{string note=InstallNote();if(note.Contains(" instead of this folder")||note.Contains("doesn't look like")){status.Text=note;status.ToolTip=note;}}Refresh();
 }
 string Summary(Dictionary<string,string> ini){
  Func<string,string> val=k=>ini.ContainsKey("picture/"+k)?ini["picture/"+k]:"default";
  string dll=Path.Combine(root,"bin","fsr","amd_fidelityfx_upscaler_dx12.dll");
  string fsr=File.Exists(dll)?"FSR runtime installed: "+FileVersionInfo.GetVersionInfo(dll).FileVersion:"FSR DLL missing";
  string xessDll=Path.Combine(root,"bin","xess","libxess.dll");
  string xess=File.Exists(xessDll)?"XeSS runtime installed: "+FileVersionInfo.GetVersionInfo(xessDll).FileVersion:"XeSS DLLs missing (bin\\xess)";
  return val("resolution")+"  /  "+val("upscaler").ToUpperInvariant()+" "+val("upscaler_mode")+"\nFrame generation: "+val("frame_generator")+" "+val("frame_generation")+"\n"+fsr+"\n"+xess;
 }
 void AddRuntime(StackPanel page,string label,string desc,string key,string[] choices,string fallback){string value=launchEnv.ContainsKey(key)?launchEnv[key]:fallback;fields.Add(new Field{Key=key,Initial=value,Runtime=true,Box=Row(page,label,desc,choices,value)});}
 void AddOption(StackPanel page,string label,string desc,string key,string[] choices,Dictionary<string,string> options,string fallback){string value=options.ContainsKey("/"+key)?options["/"+key]:fallback;fields.Add(new Field{Key="/"+key,Initial=value,Option=true,Box=Row(page,label,desc,choices,value)});}
 void Save(){
  RequireIdle();var changes=fields.Where(f=>(string)f.Box.SelectedItem!=f.Initial).ToList();bool ultimateChanged=UltimateChanged;
  string fg=Selected("picture/frame_generator"),count=Selected("picture/frame_generation");
  if((fg=="fsr"||fg=="ditto")&&(count=="3x"||count=="4x"))throw new Exception("FSR and DittoSR support 2x frame generation in this build. Choose 2x, off, or another generator.");
  string launchPath=Path.Combine(root,"bin","launch.ps1"),launch=File.ReadAllText(launchPath);
  foreach(var f in changes.Where(f=>f.Runtime))launch=Config.Env(launch,f.Key,(string)f.Box.SelectedItem);
  if(ultimateChanged)launch=UltimateSetting.Set(launch,ultimate.IsChecked==true);
  // Prepare every edit before touching disk; preserve comments and unrelated keys.
  var updates=changes.Where(f=>!f.Runtime&&!f.Option).ToDictionary(f=>f.Key,f=>(string)f.Box.SelectedItem);
  var optUpdates=changes.Where(f=>f.Option).ToDictionary(f=>f.Key,f=>(string)f.Box.SelectedItem);
  string optPath=Path.Combine(root,"options.ini");string opt=File.Exists(optPath)?File.ReadAllText(optPath):"";
  string next=Config.Patch(File.ReadAllText(Settings),updates),nextOpt=Config.Patch(opt,optUpdates);
  if(updates.Count>0)Config.Write(Settings,next);if(optUpdates.Count>0)Config.Write(optPath,nextOpt);
  if(changes.Any(f=>f.Runtime)||ultimateChanged)Config.Write(launchPath,launch);
  if(ultimateChanged)ultimateInitial=ultimate.IsChecked==true;
  string profilePath=Updates.State(root,"dashboard.ini");string profile=File.Exists(profilePath)?File.ReadAllText(profilePath):"";
  Config.Write(profilePath,Config.Patch(profile,new Dictionary<string,string>{{"launcher/console",(string)console.SelectedItem},{"launcher/skip_intro",intro.IsChecked==true?"true":"false"}}));
  foreach(var f in changes)f.Initial=(string)f.Box.SelectedItem;
  summary.Text=Summary(Config.Read(Settings));status.Text=changes.Count==0&&!ultimateChanged?"No changes to save.":"Saved "+(changes.Count+(ultimateChanged?1:0))+" settings. Backups are beside changed files.";
 }
 string Selected(string key){var f=fields.FirstOrDefault(x=>x.Key==key);return f==null?"default":(string)f.Box.SelectedItem;}
 void Launch(){
  if(firstRunMode){LaunchFirstSession();return;}
  RequireIdle();if(!WarmPrompt())return;Save();string gameFile=Path.Combine(root,"game-dir.txt");if(!File.Exists(gameFile))throw new Exception("Choose the game executable on the Play page first.");
  string game=File.ReadAllText(gameFile).Trim().Trim('"');if(!File.Exists(Path.Combine(game,"game_scarlett_master.exe"))&&!File.Exists(Path.Combine(game,"game.exe")))throw new Exception("The configured game folder no longer contains the game executable.");
  StartGameScript();status.Text="Launching Larp. Logs are in the logs folder.";
 }
 void Warm(bool scan){
  RequireIdle();if(UltimateChanged||fields.Any(f=>(string)f.Box.SelectedItem!=f.Initial))throw new Exception("Save settings before warming the cache.");
  string args="prewarm";
  if(scan){string file=Path.Combine(root,"game-dir.txt");if(!File.Exists(file))throw new Exception("Choose the game executable on the Play page first.");string game=File.ReadAllText(file).Trim().Trim('"');if(!Directory.Exists(game))throw new Exception("Configured game folder does not exist.");args+=" --scan \""+game+"\"";}
  BeginWarm(scan);Start(Path.Combine(root,"bin","larp.exe"),args,true);status.Text="Cache warm-up running. Live progress is below; output is also saved to "+Updates.Home+"/Logs/prewarm.log.";
 }
 void BeginWarm(bool scan){warmProgress=new WarmProgress();warmProgress.Begin(scan);warmLines.Clear();warmOutput.Clear();warmClock.Restart();warmCard.Visibility=Visibility.Visible;RenderWarm();}
 void ReceiveWarm(string line){warmProgress.Accept(line);warmLines.Enqueue(line);while(warmLines.Count>80)warmLines.Dequeue();warmOutput.Text=string.Join("\r\n",warmLines);warmOutput.ScrollToEnd();RenderWarm();}
 void RenderWarm(){
  warmStage.Text=warmProgress.Stage;warmDetail.Text=warmProgress.Detail;warmLatest.Text=warmProgress.LastLine;
  warmElapsed.Text=(warmProgress.HasTotal?warmProgress.Percent.ToString("F1")+"%  ·  ":"")+warmClock.Elapsed.ToString(@"hh\:mm\:ss");
  warmBar.IsIndeterminate=!warmProgress.HasTotal&&!warmProgress.Finished;warmBar.Value=warmProgress.Percent;
 }
 // Invoked only by the isolated fixture test, whose bin/larp.exe is a mock process.
 void ProgressIntegrationTest(bool expectFailure){
  BeginWarm(true);Start(Path.Combine(root,"bin","larp.exe"),"prewarm",true);
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
  timer.Tick+=(s,e)=>{
   if(warmClock.Elapsed.TotalSeconds>15&&!warmProgress.Finished){timer.Stop();File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"progress-integration-result.txt"),"FAIL timeout\r\n");window.Close();return;}
   if(!warmProgress.Finished)return;timer.Stop();
   bool ok=expectFailure?warmProgress.Stage.Contains("failed")&&warmProgress.Percent==25:warmProgress.Stage=="Warm-up finished"&&warmProgress.Percent==100&&warmProgress.ShaderSummary;
   ok=ok&&warmOutput.Text.Contains("prewarm:")&&!warmBar.IsIndeterminate;
   File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"progress-integration-result.txt"),(ok?"PASS":"FAIL")+(expectFailure?" failure":" success")+": async stdout/stderr, progress UI, process exit\r\n");window.Close();
  };timer.Start();
 }
 void Start(string executable,string arguments,bool warm){
  var info=new ProcessStartInfo(executable,arguments){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
  if(warm){foreach(string key in info.EnvironmentVariables.Keys.Cast<string>().Where(k=>k.StartsWith("LARP_")).ToArray())info.EnvironmentVariables.Remove(key);foreach(Match m in Regex.Matches(File.ReadAllText(Path.Combine(root,"bin","launch.ps1")),@"(?m)^\s*\$env:(LARP_\w+)\s*=\s*'([^']*)'"))info.EnvironmentVariables[m.Groups[1].Value]=m.Groups[2].Value;info.EnvironmentVariables["LARP_CACHE_DIR"]=Path.Combine(root,"cache");info.EnvironmentVariables["LARP_DATA_DIR"]=Path.Combine(root,"data");info.EnvironmentVariables["LARP_FSR_PATH"]=Path.Combine(root,"bin","fsr");info.EnvironmentVariables["LARP_DLSS_PATH"]=Path.Combine(root,"bin","dlss");info.RedirectStandardOutput=info.RedirectStandardError=true;}
  var process=new Process{StartInfo=info,EnableRaisingEvents=false};child=process;StreamWriter writer=null;object logLock=new object();
  if(warm){
   writer=new StreamWriter(Path.Combine(Updates.HomeDir(root,"Logs"),"prewarm.log"),false){AutoFlush=true};
   DataReceivedEventHandler output=(s,e)=>{if(e.Data!=null){lock(logLock){writer.WriteLine(e.Data);window.Dispatcher.BeginInvoke(new Action(()=>ReceiveWarm(e.Data)));}}};
   process.OutputDataReceived+=output;process.ErrorDataReceived+=output;
  }
  busy=true;process.Exited+=(s,e)=>{
   process.WaitForExit();int code=process.ExitCode;if(writer!=null)lock(logLock)writer.Dispose();
   window.Dispatcher.BeginInvoke(new Action(()=>{busy=false;if(warm){warmClock.Stop();warmProgress.End(code);RenderWarm();if(code==0&&!warmProgress.NoCatalog)WarmState.Record(root);RefreshWarmStatus();}else RefreshWarmStatus();status.Text=(warm?"Cache warming":"Game session")+" ended. Exit code: "+code+". See logs for details.";if(!warm&&firstRunMode&&File.Exists(Settings)){try{Load();status.Text=code==0?"First-session setup complete. Graphics settings are ready.":"First session exited with code "+code+". Graphics settings loaded; check logs/play.log for the error.";}catch(Exception ex){status.Text="First session ended: "+ex.Message;}}Refresh();}));
  };
  try{if(!process.Start())throw new Exception("Could not start Larp.");if(warm){process.BeginOutputReadLine();process.BeginErrorReadLine();}process.EnableRaisingEvents=true;Refresh();}
  catch{busy=false;if(writer!=null)writer.Dispose();if(warm){warmClock.Stop();warmProgress.End(-1);RenderWarm();}throw;}
 }
 void OpenFolder(string relative){var path=Path.Combine(root,relative);if(!Directory.Exists(path))throw new Exception("Folder does not exist yet: "+path);Process.Start("explorer.exe","\""+path+"\"");}
 void OpenFile(string path){if(!File.Exists(path))throw new Exception("File does not exist: "+path);Process.Start("notepad.exe","\""+path+"\"");}
 static void SelfTest(){
  WarmProgress.Test();UltimateSetting.Test();
  string source="; keep\r\n[picture]\r\nupscaler = fsr\r\nresolution = 2560x1440\r\n\r\n[untested]\r\nother = 2\r\n";
  string patched=Config.Patch(source,new Dictionary<string,string>{{"picture/upscaler","off"},{"picture/new_key","default"}});
  if(!patched.Contains("; keep")||!patched.Contains("other = 2")||!patched.Contains("upscaler = off")||patched.IndexOf("new_key")>patched.IndexOf("[untested]"))throw new Exception("INI preservation test failed");
  string added=Config.Patch("",new Dictionary<string,string>{{"launcher/console","Series S"}});if(added.IndexOf("[launcher]")>added.IndexOf("console ="))throw new Exception("New section insertion failed");
  string flat=Config.Patch("",new Dictionary<string,string>{{"/frame_rate","60"}});if(flat.Contains("["))throw new Exception("Flat options.ini gained a section");
  string launch="Get-ChildItem env:LARP_* | ForEach-Object { Remove-Item $_ }\r\n$env:LARP_TRAINER = '1'\r\n";
  string env=Config.Env(launch,"LARP_PIPELINE_WAIT_MS","8");if(!env.Contains("$env:LARP_PIPELINE_WAIT_MS = '8'"))throw new Exception("Environment insert failed");
  env=Config.Env(env,"LARP_PIPELINE_WAIT_MS","16");if(env.Contains("= '8'")||Regex.Matches(env,"LARP_PIPELINE_WAIT_MS").Count!=1)throw new Exception("Environment replace failed");
  bool refused=false;try{Config.Env(launch,"LARP_TEST","';evil");}catch{refused=true;}if(!refused)throw new Exception("Unsafe environment value accepted");
  string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"self-test-temp");Directory.CreateDirectory(dir);string file=Path.Combine(dir,"settings.ini");File.WriteAllText(file,source);var keepBackupRoot=Config.BackupRoot;Config.BackupRoot=null;Config.Write(file,patched);Config.BackupRoot=keepBackupRoot;if(File.ReadAllText(file)!=patched||Directory.GetFiles(Path.Combine(dir,"launcher-backups","config"),"*.bak").Length==0)throw new Exception("Backup test failed");
  File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"self-test-result.txt"),"PASS: INI preservation and section insertion; environment insert/replace and unsafe-value rejection; backup and atomic write; warm-up output parsing, changing totals, empty catalog, and failure state.\r\n");
 }
}
}
