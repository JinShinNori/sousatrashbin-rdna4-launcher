using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace LarpDashboard {
partial class Launcher {
 bool firstRunMode;TextBox firstGamePath;
 static bool ValidGame(string file){return !string.IsNullOrWhiteSpace(file)&&File.Exists(file)&&(Path.GetFileName(file).Equals("game_scarlett_master.exe",StringComparison.OrdinalIgnoreCase)||Path.GetFileName(file).Equals("game.exe",StringComparison.OrdinalIgnoreCase));}
 void PrepareFirstRun(){
  firstRunMode=true;loadedConfiguration=false;tabs.Items.Clear();fields.Clear();trainerCards.Clear();autoCheck=null;updateEpoch++;
  var setup=Page("First session","Choose a console profile and your game executable, then press PLAY. Larp creates its configuration during this first session.");
  setup.Children.Add(new TextBlock{Text="Your Larp installation is ready. Let’s connect your game.",FontSize=19,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)});
  setup.Children.Add(new TextBlock{Text=InstallNote(),TextWrapping=TextWrapping.Wrap,FontSize=12.5,Opacity=0.85,Margin=new Thickness(0,0,0,18)});
  var prefs=Config.Read(Updates.State(root,"dashboard.ini"));
  console=Row(setup,"Console profile","Series X uses the higher console profile. Series S uses the lighter console profile.",new[]{"Series X","Series S"},prefs.ContainsKey("launcher/console")?prefs["launcher/console"]:"Series X");
  AddUltimateOption(setup);
  setup.Children.Add(new TextBlock{Text="Game executable",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,8,0,7)});
  firstGamePath=new TextBox{MinHeight=40,Margin=new Thickness(0,0,0,12),ToolTip="Choose game_scarlett_master.exe or game.exe from your game-files folder."};setup.Children.Add(firstGamePath);
  string configured=Path.Combine(root,"game-dir.txt");if(File.Exists(configured)){string folder=File.ReadAllText(configured).Trim().Trim('"');firstGamePath.Text=new[]{"game_scarlett_master.exe","game.exe"}.Select(n=>Path.Combine(folder,n)).FirstOrDefault(ValidGame)??"";}
  firstGamePath.TextChanged+=(s,e)=>Refresh();
  ButtonRow(setup,"Choose game executable",()=>{if(busy||Running())throw new Exception("Close the game before changing the setup.");using(var dialog=new System.Windows.Forms.OpenFileDialog{Filter="Game executable|game_scarlett_master.exe;game.exe",Title="Choose the GAME executable, not larp.exe"}){if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK)firstGamePath.Text=dialog.FileName;}});
  intro=new CheckBox{Content="Skip intro",IsChecked=true,Margin=new Thickness(0,10,0,18)};setup.Children.Add(intro);
  setup.Children.Add(new TextBlock{Text="PLAY starts the game directly using the selected Series S/X profile. You do not need to open another launcher. After the first session ends, the graphics settings load here automatically.",TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),Margin=new Thickness(0,0,0,18)});
  setup.Children.Add(SetupGuide(false));tabs.SelectedIndex=0;status.Text=ValidGame(firstGamePath.Text)?"Choose Series S or X, then PLAY to start the first session.":"Choose Series S or X and the game executable to enable PLAY.";Refresh();
 }
 void LaunchFirstSession(){
  if(busy||Running())throw new Exception("The game is already running.");
  if(!string.Equals(Config.ResolveRoot(rootBox.Text),root,StringComparison.OrdinalIgnoreCase))throw new Exception("Click Load after changing Launcher Location.");
  if(!ValidGame(firstGamePath.Text))throw new Exception("Choose game_scarlett_master.exe or game.exe first.");
  SaveFirstRunUltimate();
  string game=Path.GetFullPath(firstGamePath.Text);Config.Write(Path.Combine(root,"game-dir.txt"),Path.GetDirectoryName(game)+Environment.NewLine);
  string profile=Updates.State(root,"dashboard.ini");Config.Write(profile,Config.Patch(File.Exists(profile)?File.ReadAllText(profile):"",new Dictionary<string,string>{{"launcher/console",(string)console.SelectedItem},{"launcher/skip_intro",intro.IsChecked==true?"true":"false"}}));
  StartGameScript();status.Text="First session starting as "+console.SelectedItem+". Larp will create its configuration automatically.";
 }
 void StartGameScript(){
  string script=Path.Combine(root,"bin","launch.ps1");string args="-NoProfile -ExecutionPolicy Bypass -File \""+script+"\"";
  if((string)console.SelectedItem=="Series S")args+=" -SeriesS";if(intro.IsChecked!=true)args+=" -Intro";
  Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell","v1.0","powershell.exe"),args,false);
 }
 void FirstRunFlowTest(string selected){
  if(!firstRunMode||loadedConfiguration)throw new Exception("Test did not start in the uninitialized first-session screen.");
  firstGamePath.Text=Path.Combine(root,"fake-game","game.exe");console.SelectedItem=selected;intro.IsChecked=true;
  if(!play.IsEnabled||save.IsEnabled)throw new Exception("First-run controls are not ready.");Launch();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};var started=DateTime.UtcNow;
  timer.Tick+=(s,e)=>{
   if((DateTime.UtcNow-started).TotalSeconds>20){timer.Stop();File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"first-run-flow-results.txt"),"FAIL timeout "+selected+"\r\n");window.Close();return;}
   if(busy)return;timer.Stop();string args=File.Exists(Path.Combine(root,"first-run-args.txt"))?File.ReadAllText(Path.Combine(root,"first-run-args.txt")) : "";
   bool ok=loadedConfiguration&&!firstRunMode&&File.Exists(Settings)&&play.IsEnabled&&tabs.Items.Count==11&&args.Contains("--execute")&&(selected=="Series S"?args.Contains("--console|series-s"):!args.Contains("--console"));
   File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"first-run-flow-results.txt"),(ok?"PASS ":"FAIL ")+selected+": first-run screen → selected game/profile → mock runner → settings created → Home ready\r\n");window.Close();
  };timer.Start();
 }
}
}
