using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Controls;using System.Windows.Media;using Microsoft.Win32;
namespace LarpDashboard {
// Whether the shader/pipeline cache matches this install. A pre-warm that finished is recorded with the
// larp.exe it ran with, the GPU driver and how many pipelines the game had drawn by then; any of the first
// two changing (new Sousa build, driver update) or an empty cache means the cache needs warming again.
static class WarmState {
 public static string ExeId(string root){var f=new FileInfo(Path.Combine(root,"bin","larp.exe"));return f.Exists?f.Length+"-"+f.LastWriteTimeUtc.Ticks:"none";}
 public static string Driver(){
  try{using(var cls=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")){if(cls==null)return "unknown";
   var found=new List<string>();foreach(var name in cls.GetSubKeyNames()){if(!name.All(char.IsDigit))continue;try{using(var k=cls.OpenSubKey(name)){if(k==null)continue;string desc=k.GetValue("DriverDesc") as string??"",ver=k.GetValue("DriverVersion") as string;if(ver!=null&&(desc.IndexOf("Radeon",StringComparison.OrdinalIgnoreCase)>=0||desc.IndexOf("AMD",StringComparison.OrdinalIgnoreCase)>=0))found.Add(ver);}}catch{}}
   return found.Count>0?string.Join(",",found):"unknown";}}catch{return "unknown";}
 }
 public static int Drawn(string root){string f=Path.Combine(root,"cache","pipelines","drawn-pipelines.txt");try{return File.Exists(f)?File.ReadLines(f).Count(l=>l.Trim().Length>0):0;}catch{return 0;}}
 static bool CacheEmpty(string root){string d=Path.Combine(root,"cache","pipelines");try{return !Directory.Exists(d)||!Directory.EnumerateDirectories(d,"blobs-*").Any(b=>Directory.EnumerateFiles(b).Any());}catch{return true;}}
 public static void Record(string root){var ini=new Dictionary<string,string>{{"/exe",ExeId(root)},{"/driver",Driver()},{"/drawn",Drawn(root).ToString()},{"/when",DateTime.Now.ToString("yyyy-MM-dd HH:mm")}};string p=Updates.State(root,"warm-state.ini");Config.Write(p,Config.Patch(File.Exists(p)?File.ReadAllText(p):"",ini));}
 public static Color Warn{get{return Color.FromRgb(255,107,107);}} public static Color Ok{get{return Color.FromRgb(74,222,128);}} public static Color Info{get{return Color.FromRgb(251,191,36);}}
 // The game's own startup summary in the last log: what it found (or not) in the cache at that launch.
 static Dictionary<string,long> LastLaunch(string root,out DateTime when){
  when=DateTime.MinValue;var result=new Dictionary<string,long>();
  foreach(var name in new[]{"play.log","play.log.err"}){string f=Path.Combine(root,"logs",name);if(!File.Exists(f))continue;
   try{string made=null,queued=null;using(var fs=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var r=new StreamReader(fs)){string l;while((l=r.ReadLine())!=null){if(l.Contains("every queued one is made"))made=l;else if(l.Contains("are queued listed="))queued=l;}}
    if(made==null)continue;foreach(var line in new[]{made,queued}){if(line==null)continue;foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(line,@"(\w+)=(\d+)(?:\s|$)"))result[m.Groups[1].Value]=long.Parse(m.Groups[2].Value);}
    when=File.GetLastWriteTime(f);return result;}catch{}}
  return result;
 }
 static bool Empty(string dir,string pattern){try{return !Directory.Exists(dir)||!Directory.EnumerateFiles(dir,pattern,SearchOption.AllDirectories).Any();}catch{return true;}}
 // Two lines for the Home card: shader status, pipeline status.
 public static Tuple<string,Color>[] Describe(string root){
  string exePath=Path.Combine(root,"bin","larp.exe");DateTime exeTime=File.Exists(exePath)?File.GetLastWriteTime(exePath):DateTime.MinValue;
  var st=Config.Read(Updates.State(root,"warm-state.ini"));Func<string,string> v=k=>st.ContainsKey("/"+k)?st["/"+k]:null;
  bool warmedThisExe=v("exe")==ExeId(root);DateTime warmedAt;DateTime.TryParse(v("when")??"",out warmedAt);
  string drv=Driver();bool driverChanged=drv!="unknown"&&v("driver")!=null&&v("driver")!="unknown"&&v("driver")!=drv;
  DateTime logTime;var last=LastLaunch(root,out logTime);bool logValid=last.Count>0&&logTime>exeTime;
  if(!driverChanged&&(logValid||warmedThisExe)&&v("driver")==null){var ini=new Dictionary<string,string>{{"/driver",drv}};string p=Updates.State(root,"warm-state.ini");Config.Write(p,Config.Patch(File.Exists(p)?File.ReadAllText(p):"",ini));}
  bool warmNewer=warmedThisExe&&warmedAt>logTime;
  Tuple<string,Color> shader,pipe;
  // shaders: translated from the game's own and kept in cache\shaders; a new larp.exe translates them again
  if(Empty(Path.Combine(root,"cache","shaders"),"*"))shader=Tuple.Create("Shader status: \u26A0 needs pre-warm (cache is empty)",Warn);
  else if(!logValid&&!warmedThisExe)shader=Tuple.Create("Shader status: \u26A0 needs pre-warm (new Larp build)",Warn);
  else if(warmNewer||!logValid)shader=Tuple.Create("Shader status: \u2714 ready (pre-warmed "+v("when")+")",Ok);
  else{long hit=last.ContainsKey("shader_cache_hits")?last["shader_cache_hits"]:0,miss=last.ContainsKey("shader_cache_misses")?last["shader_cache_misses"]:0;
   shader=miss==0?Tuple.Create("Shader status: \u2714 ready ("+hit.ToString("N0")+" from cache, 0 missing)",Ok):Tuple.Create("Shader status: \u26A0 "+miss.ToString("N0")+" were missing at the last launch, pre-warm recommended",Warn);}
  // pipelines: compiled by the AMD driver into cache\pipelines\blobs-*; a driver or larp update needs them again
  if(CacheEmpty(root))pipe=Tuple.Create("Pipeline status: \u26A0 needs pre-warm (cache is empty)",Warn);
  else if(driverChanged)pipe=Tuple.Create("Pipeline status: \u26A0 needs pre-warm (AMD driver updated)",Warn);
  else if(!logValid&&!warmedThisExe)pipe=Tuple.Create("Pipeline status: \u26A0 needs pre-warm (new Larp build)",Warn);
  else if(warmNewer||!logValid)pipe=Tuple.Create("Pipeline status: \u2714 ready (pre-warmed "+v("when")+")",Ok);
  else{long made=last.ContainsKey("made")?last["made"]:0,cold=last.ContainsKey("created_without_blob")?last["created_without_blob"]:0;
   pipe=cold==0?Tuple.Create("Pipeline status: \u2714 ready ("+made.ToString("N0")+" from cache, 0 compiled)",Ok):Tuple.Create("Pipeline status: \u21BB "+cold.ToString("N0")+" had to be compiled at the last launch, pre-warm recommended",Info);}
  return new[]{shader,pipe};
 }
}
// A rounded status pill: coloured dot, small caps label, one-word state; the full reason in its tooltip.
class StatusChip {
 public Border Root;TextBlock state,detail,icon;System.Windows.Shapes.Ellipse dot;Border bar;
 public StatusChip(string label){
  dot=new System.Windows.Shapes.Ellipse{Width=7,Height=7,Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
  var top=new StackPanel{Orientation=Orientation.Horizontal};top.Children.Add(dot);top.Children.Add(new TextBlock{Text=label,FontSize=10,FontWeight=FontWeights.SemiBold,Opacity=0.8,VerticalAlignment=VerticalAlignment.Center});
  icon=new TextBlock{FontSize=13.5,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,6,0),VerticalAlignment=VerticalAlignment.Center};
  state=new TextBlock{FontSize=13.5,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
  var line=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,2,0,0)};line.Children.Add(icon);line.Children.Add(state);
  detail=new TextBlock{FontSize=11,Opacity=0.8,TextTrimming=TextTrimming.CharacterEllipsis};
  var body=new StackPanel{Margin=new Thickness(10,0,0,0)};body.Children.Add(top);body.Children.Add(line);body.Children.Add(detail);
  bar=new Border{Width=4,CornerRadius=new CornerRadius(2)};var row=new DockPanel();DockPanel.SetDock(bar,Dock.Left);row.Children.Add(bar);row.Children.Add(body);
  Root=new Border{Child=row,CornerRadius=new CornerRadius(12),Padding=new Thickness(8,7,12,7),BorderThickness=new Thickness(1)};
 }
 public void Set(Tuple<string,Color> s){
  string text=s.Item1;int colon=text.IndexOf(':');if(colon>=0)text=text.Substring(colon+1).Trim();text=text.TrimStart('\u26A0','\u2714','\u21BB',' ');
  string head=text,why="";int p=text.IndexOf(" (");if(p>0){head=text.Substring(0,p);why=text.Substring(p+2).TrimEnd(')');}
  else{int c=text.IndexOf(", ");if(c>0){head=text.Substring(c+2);why=text.Substring(0,c);}}
  head=head.Length>0?char.ToUpper(head[0])+head.Substring(1):head;
  var c2=s.Item2;bool needs=c2==WarmState.Warn,rec=c2==WarmState.Info;
  icon.Text=needs?"\u26A0":rec?"\u21BB":"\u2714";icon.Foreground=state.Foreground=new SolidColorBrush(c2);
  state.Text=head;detail.Text=why;dot.Fill=new SolidColorBrush(c2);bar.Background=new SolidColorBrush(c2);
  Root.Background=new SolidColorBrush(Color.FromArgb(70,c2.R,c2.G,c2.B));Root.BorderBrush=new SolidColorBrush(Color.FromArgb(170,c2.R,c2.G,c2.B));Root.ToolTip=s.Item1;
  if(needs){var glow=new System.Windows.Media.Effects.DropShadowEffect{Color=c2,BlurRadius=16,ShadowDepth=0,Opacity=0.3};Root.Effect=glow;glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(0.15,0.65,new Duration(TimeSpan.FromSeconds(1.2))){AutoReverse=true,RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever});}
  else Root.Effect=null;
 }
}
partial class Launcher {
 class WarmWidget{public StatusChip Shader,Pipe;public Button Button;}
 readonly List<WarmWidget> warmWidgets=new List<WarmWidget>();
 // 2 = needs pre-warm, 1 = re-warm recommended, 0 = ready
 static int Severity(Tuple<string,Color> s){var c=s.Item2;return c==WarmState.Warn?2:c==WarmState.Info?1:0;}
 StackPanel BuildWarmCard(){
  var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  var head=new DockPanel();var button=new Button{FontSize=12.5,Padding=new Thickness(14,4,14,4),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};button.Click+=(s,e)=>Guard(()=>Warm(true));DockPanel.SetDock(button,Dock.Right);head.Children.Add(button);
  var title=new StackPanel{VerticalAlignment=VerticalAlignment.Center};title.Children.Add(new TextBlock{Text="Pre-Warm Shaders + Pipelines",Foreground=Brushes.White,FontSize=15,FontWeight=FontWeights.SemiBold});
  title.Children.Add(new TextBlock{Text="Run after installing or updating (5-12 min).",Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),FontSize=12,TextWrapping=TextWrapping.Wrap});head.Children.Add(title);panel.Children.Add(head);
  var chips=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,10,0,0)};var w=new WarmWidget{Shader=new StatusChip("SHADERS"),Pipe=new StatusChip("PIPELINES"),Button=button};w.Pipe.Root.Margin=new Thickness(6,0,0,0);chips.Children.Add(w.Shader.Root);chips.Children.Add(w.Pipe.Root);panel.Children.Add(chips);
  warmWidgets.Add(w);RefreshWarmStatus();return panel;
 }
 void RefreshWarmStatus(){
  if(root==null)return;Tuple<string,Color>[] d;
  try{d=WarmState.Describe(root);}catch(Exception ex){d=new[]{Tuple.Create("Shader status: unknown ("+ex.Message+")",Color.FromRgb(200,185,215)),Tuple.Create("Pipeline status: unknown",Color.FromRgb(200,185,215))};}
  int sev=Math.Max(Severity(d[0]),Severity(d[1]));
  foreach(var w in warmWidgets){w.Shader.Set(d[0]);w.Pipe.Set(d[1]);
   if(sev==2){w.Button.Content="\u26A0 Pre-Warm Now";w.Button.Background=(Brush)window.FindResource("Sunset");w.Button.Opacity=1;w.Button.ToolTip="Your shader or pipeline cache is out of date. Pre-warming now avoids a long first load and stutters.";}
   else if(sev==1){w.Button.Content="\u21BB Re-Warm (recommended)";w.Button.ClearValue(Control.BackgroundProperty);w.Button.Opacity=1;w.Button.ToolTip="The game had to build some while loading last time. A re-warm stores them for next time.";}
   else{w.Button.Content="\u2714 Warmed up \u2022 Re-warm";w.Button.ClearValue(Control.BackgroundProperty);w.Button.Opacity=0.8;w.Button.ToolTip="Everything is cached. You only need this after a Larp or driver update.";}}
  if(sev==2&&status!=null&&!busy)status.Text="\u26A0 Shaders/pipelines need a pre-warm - see the Pre-Warm card on Home.";
 }
 // Before PLAY: offer a pre-warm when the cache is out of date. Returns false when the warm-up was started instead.
 bool WarmPrompt(){
  Tuple<string,Color>[] d;try{d=WarmState.Describe(root);}catch{return true;}
  if(Math.Max(Severity(d[0]),Severity(d[1]))<2)return true;
  var r=MessageBox.Show(window,d[0].Item1+"\n"+d[1].Item1+"\n\nPre-warm now (5-12 min) for a faster first load and fewer stutters?\n\nYes = pre-warm now, then press PLAY when it's done\nNo = play anyway","Pre-warm recommended",MessageBoxButton.YesNoCancel,MessageBoxImage.Warning);
  if(r==MessageBoxResult.Yes){Warm(true);return false;}
  return r==MessageBoxResult.No;
 }
}
}
