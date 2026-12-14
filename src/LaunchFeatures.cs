using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace LarpDashboard {
partial class Launcher {
 int notificationPage=8;bool updateOperation;string notifiedTag;System.Windows.Forms.NotifyIcon updateTray;
 Release latestRelease;string downloadedArchive;bool checkingUpdate;int updateEpoch;
 TextBlock releaseInfo,updateNotice,saveInfo;ProgressBar downloadBar;Button downloadButton,installButton,checkButton;
 CheckBox autoCheck,experimental;ListBox saveLocations;DispatcherTimer updateTimer;
 void FeaturePages(){
  latestRelease=null;downloadedArchive=null;updateEpoch++;
  var page=Page("Updates","Unofficial launcher for SousaTrashBin’s AMD runtime. Downloads come directly from the project’s official releases page (git.gtahub.st).");
  var prefs=Config.Read(Updates.State(root,"dashboard.ini"));
  autoCheck=new CheckBox{Content="Check at startup and every 30 minutes while this launcher is open",IsChecked=!prefs.ContainsKey("updates/auto_check")||prefs["updates/auto_check"]=="true",Margin=new Thickness(0,0,0,12)};
  experimental=new CheckBox{Content="Include experimental / prerelease builds",IsChecked=prefs.ContainsKey("updates/experimental")&&prefs["updates/experimental"]=="true",Margin=new Thickness(0,0,0,20)};
  page.Children.Add(autoCheck);page.Children.Add(experimental);
  autoCheck.Click+=(s,e)=>Guard(StoreUpdatePreferences);experimental.Click+=(s,e)=>{Guard(StoreUpdatePreferences);latestRelease=null;downloadedArchive=null;downloadButton.IsEnabled=installButton.IsEnabled=false;};
  updateNotice=new TextBlock{Text="No check performed yet.",TextWrapping=TextWrapping.Wrap,FontSize=17,Margin=new Thickness(0,0,0,12)};page.Children.Add(updateNotice);
  releaseInfo=new TextBlock{Text=Updates.Installed(root),TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),Margin=new Thickness(0,0,0,18)};page.Children.Add(releaseInfo);
  page.Children.Add(new TextBlock{Text="Installing replaces the runtime EXE. Your settings, saves and mods are kept; replaced files are backed up.",TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),Margin=new Thickness(0,0,0,16)});
  checkButton=new Button{Content="Check for updates",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12)};checkButton.Click+=async(s,e)=>await CheckUpdates(true);page.Children.Add(checkButton);
  downloadButton=new Button{Content="Download update ZIP",HorizontalAlignment=HorizontalAlignment.Left,IsEnabled=false,Margin=new Thickness(0,0,0,12)};downloadButton.Click+=async(s,e)=>await DownloadUpdate(false);page.Children.Add(downloadButton);
  installButton=new Button{Content="Download & install update",HorizontalAlignment=HorizontalAlignment.Left,IsEnabled=false,Margin=new Thickness(0,0,0,12)};installButton.Click+=async(s,e)=>await DownloadUpdate(true);page.Children.Add(installButton);
  ButtonRow(page,"Read release notes",()=>{if(latestRelease==null)throw new Exception("Check for updates first.");var notes=new Window{Title=latestRelease.Tag+" — release notes",Owner=window,Width=780,Height=580,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=new TextBox{Text=latestRelease.Notes,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(20)}};notes.ShowDialog();});
  ButtonRow(page,"Open releases page",()=>Process.Start(Updates.Page));
  downloadBar=new ProgressBar{Height=8,BorderThickness=new Thickness(0),Minimum=0,Maximum=100,Foreground=new SolidColorBrush(Color.FromRgb(255,160,161)),Background=new SolidColorBrush(Color.FromRgb(80,46,72)),Margin=new Thickness(0,8,0,14)};page.Children.Add(downloadBar);
  page.Children.Add(new TextBlock{Text="Install only when the game is closed. The updater verifies the ZIP checksum, backs up replaced files, and preserves saves, cache, mods, graphics configuration, Ultimate Edition and pipeline-wait settings. Installation replaces your runtime EXE, including custom runtime patches. This updates Larp, not this launcher itself.",TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240))});
  AddRepairOption(page);
  var saves=Page("Saves","Find the save storage belonging to the currently selected Larp installation. Nothing is moved or converted.");
  saveLocations=new ListBox{Background=new SolidColorBrush(Color.FromArgb(220,48,15,66)),Foreground=Brushes.White,BorderThickness=new Thickness(0),MinHeight=100,MaxHeight=210,Padding=new Thickness(12),Margin=new Thickness(0,0,0,15)};saves.Children.Add(saveLocations);
  saveInfo=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),Margin=new Thickness(0,0,0,18)};saves.Children.Add(saveInfo);
  saveLocations.SelectionChanged+=(s,e)=>DescribeSaves();
  ButtonRow(saves,"Locate / refresh save folders",FindSaves);
  ButtonRow(saves,"Open selected save folder",()=>{string path=SelectedSave();Process.Start("explorer.exe","\""+path+"\"");});
  ButtonRow(saves,"Copy save-folder path",()=>{Clipboard.SetText(SelectedSave());status.Text="Save-folder path copied.";});
  var sectionsRow=new Grid{Margin=new Thickness(0,0,0,16)};
  sectionsRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  sectionsRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  var ownSection=SaveSection("This launcher's own saves",content=>{
   var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,12)};
   var export=new Button{Content="Export saves to ZIP",Margin=new Thickness(0,0,10,0)};export.Click+=async(s,e)=>await ExportSelectedSave();row.Children.Add(export);
   var import=new Button{Content="Import saves from ZIP"};import.Click+=async(s,e)=>await ImportSelectedSave();row.Children.Add(import);
   content.Children.Add(row);
   content.Children.Add(new TextBlock{Text="Close the game first. Import only accepts ZIPs exported by this launcher's own \"Export saves to ZIP\" above (verified by checksum). The complete previous storage is preserved in the launcher's Backups folder.",TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240))});
  });ownSection.Margin=new Thickness(0,0,8,0);
  var otherSection=SaveSection("From another launcher (Bogdy, dilih, etc.)",content=>{
   var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,12)};
   var importFolder=new Button{Content="Import save folder",Margin=new Thickness(0,0,10,0)};importFolder.Click+=async(s,e)=>await ImportSaveFolder();row.Children.Add(importFolder);
   var importArchive=new Button{Content="Import save ZIP"};importArchive.Click+=async(s,e)=>await ImportSaveArchive();row.Children.Add(importArchive);
   content.Children.Add(row);
   content.Children.Add(new TextBlock{Text="Pick that other launcher's save folder (the one containing Player~, SARC####~, SettingsProfileSettings~ subfolders) or its save ZIP directly — no manifest needed either way. Your current saves here are backed up first.",TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240))});
  });otherSection.Margin=new Thickness(8,0,0,0);Grid.SetColumn(otherSection,1);
  sectionsRow.Children.Add(ownSection);sectionsRow.Children.Add(otherSection);
  saves.Children.Add(sectionsRow);
  FindSaves();TrainerPage();
 }
 string SelectedSave(){if(saveLocations.SelectedItem==null)throw new Exception("No save folder selected. Launch this runtime once to create its storage.");return (string)saveLocations.SelectedItem;}
 // A bordered, titled group — same card look as TrainerCard — used side by side so the Saves page
 // reads as two distinct sections instead of one long flat list of buttons.
 Border SaveSection(string title,Action<StackPanel> body){
  var content=new StackPanel();content.Children.Add(new TextBlock{Text=title,FontSize=18,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,12),TextWrapping=TextWrapping.Wrap});
  body(content);
  return new Border{Child=content,Padding=new Thickness(20),Background=new SolidColorBrush(Color.FromArgb(220,48,15,66)),CornerRadius=new CornerRadius(14)};
 }
 void FindSaves(){saveLocations.ItemsSource=Updates.SaveFolders(root);if(saveLocations.Items.Count>0)saveLocations.SelectedIndex=0;else saveInfo.Text="No data/<title>/storage folder found in this Larp installation. Choose the correct runtime folder at the top and click Load.";}
 void DescribeSaves(){if(saveLocations.SelectedItem==null)return;string path=(string)saveLocations.SelectedItem;var files=new DirectoryInfo(path).GetFiles();saveInfo.Text=files.Length+" files at this storage root. Subfolders are included when you open it."+(files.Length>0?"\nLatest file change: "+files.Max(f=>f.LastWriteTime).ToString("g"):"")+"\n"+path;}
 void StoreUpdatePreferences(){string path=Updates.State(root,"dashboard.ini");Config.Write(path,Config.Patch(File.Exists(path)?File.ReadAllText(path):"",new Dictionary<string,string>{{"updates/auto_check",autoCheck.IsChecked==true?"true":"false"},{"updates/experimental",experimental.IsChecked==true?"true":"false"}}));}
 void InitUpdateChecks(string[] args){
  window.Closing+=(s,e)=>{if(updateOperation){e.Cancel=true;MessageBox.Show(window,"Wait for the current operation to finish before closing.","Update in progress");}};
  window.Closed+=(s,e)=>{if(updateTray!=null)updateTray.Dispose();};
  if(args.Contains("--preview")||args.Contains("--progress-test")||args.Contains("--no-update-check"))return;
  window.Loaded+=async(s,e)=>{if(autoCheck!=null&&autoCheck.IsChecked==true){await CheckUpdates(false);await CheckTrainerUpdates(false);}};
  updateTimer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(30)};updateTimer.Tick+=async(s,e)=>{if(autoCheck!=null&&autoCheck.IsChecked==true&&!busy){await CheckUpdates(false);await CheckTrainerUpdates(false);}};updateTimer.Start();
 }
 async Task CheckUpdates(bool manual){
  if(checkingUpdate||busy)return;checkingUpdate=true;int epoch=updateEpoch;string folder=root;bool include=experimental.IsChecked==true;
  checkButton.IsEnabled=false;updateNotice.Text="Checking for updates…";if(bannerUpdate!=null)bannerUpdate.Text="Current version: checking for updates…";downloadBar.IsIndeterminate=true;
  try{
   var releases=await Updates.Fetch();if(epoch!=updateEpoch)return;
   var release=releases.FirstOrDefault(r=>include||!r.Experimental);if(release==null)throw new Exception("No unambiguous Windows update ZIP found. Open the releases page to review packages.");
   string state=await Task.Run(()=>Updates.CompareCatalog(folder,release,releases));if(epoch!=updateEpoch)return;
   latestRelease=release;downloadedArchive=null;SetDashboardRelease(state,release);
   if(bannerUpdate!=null){bannerUpdate.Text=state=="current"?"Current version: Latest · "+release.Tag:state=="update"?"● Update available · "+release.Tag+" — open Updates":state=="ahead"?"Current version: newer than latest release":"Current version: unverified · Latest: "+release.Tag;bannerUpdate.Visibility=Visibility.Visible;}
   updateNotice.Text=state=="current"?"You’re up to date.":state=="update"?"Update available: "+release.Tag:state=="ahead"?"Your installed version is newer than this release.":"Latest release: "+release.Tag+" — installed EXE differs; review before replacing.";
   releaseInfo.Text="Installed: "+Updates.Installed(folder)+"\nLatest: "+release.Tag+" · "+release.Published.ToLocalTime().ToString("g")+"\n"+release.AssetName+" · "+(release.Size/1048576.0).ToString("F1")+" MB";
   bool verified=!string.IsNullOrEmpty(release.Digest)&&System.Text.RegularExpressions.Regex.IsMatch(release.Digest,@"^sha256:[0-9a-fA-F]{64}$");downloadButton.IsEnabled=verified;installButton.IsEnabled=verified&&state!="current"&&state!="ahead";if(!verified)updateNotice.Text+="\nThis release doesn’t publish a SHA-256 for its ZIP, so the launcher can’t verify it. Use “Open releases page” to download it manually.";
   if(state=="update"){status.Text="Update available: "+release.Tag+". Open Updates to download or install.";window.Title="SousaTrashBIN RDNA4 AMD — update available";if(!manual&&notifiedTag!=release.Tag){notifiedTag=release.Tag;if(updateTray==null){updateTray=new System.Windows.Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Information,Text="SousaTrashBIN RDNA4 AMD",Visible=true};updateTray.BalloonTipClicked+=(s,e)=>{window.Activate();tabs.SelectedIndex=notificationPage;};}notificationPage=8;updateTray.ShowBalloonTip(7000,"SousaTrashBIN RDNA4 AMD update",release.Tag+" is available. Open Updates to review and install.",System.Windows.Forms.ToolTipIcon.Info);}}
  }catch(Exception ex){if(epoch==updateEpoch){updateNotice.Text="Update check unavailable: "+ex.Message;if(bannerUpdate!=null)bannerUpdate.Text="Current version: update check unavailable — try Updates";if(manual)status.Text="Couldn’t check for updates. Your installation is unchanged.";}}
  finally{checkingUpdate=false;if(epoch==updateEpoch){checkButton.IsEnabled=true;downloadBar.IsIndeterminate=false;}}
 }
 async Task DownloadUpdate(bool install){
  if(latestRelease==null)return;Release release=latestRelease;string folder=root;
  try{
   RequireIdle();if(UltimateChanged||fields.Any(f=>(string)f.Box.SelectedItem!=f.Initial))throw new Exception("Save or reload your pending settings before updating.");
   if(install)Updates.RequireStopped(folder);updateOperation=true;busy=true;Refresh();downloadButton.IsEnabled=installButton.IsEnabled=checkButton.IsEnabled=false;
   if(string.IsNullOrEmpty(downloadedArchive)||!File.Exists(downloadedArchive))downloadedArchive=await Updates.Download(folder,release,(percent,message)=>window.Dispatcher.BeginInvoke(new Action(()=>{downloadBar.Value=percent;updateNotice.Text=message;})));
   if(install){
    Updates.RequireStopped(folder);updateNotice.Text="Backing up and installing "+release.Tag+"…";
    string backup=await Task.Run(()=>Updates.Install(folder,release,downloadedArchive,(percent,message)=>window.Dispatcher.BeginInvoke(new Action(()=>{downloadBar.Value=percent;updateNotice.Text=message;}))));
    busy=false;Load();tabs.SelectedIndex=8;updateNotice.Text="Installed "+release.Tag+". Backup: "+backup;status.Text="Runtime update installed. Your saves and custom settings were preserved.";
   }else{updateNotice.Text="Verified ZIP saved: "+downloadedArchive;installButton.Content="Install downloaded update";installButton.IsEnabled=true;status.Text="Update downloaded. Nothing installed yet.";}
  }catch(Exception ex){updateNotice.Text="Update stopped: "+ex.Message;MessageBox.Show(window,ex.Message,"Update stopped",MessageBoxButton.OK,MessageBoxImage.Warning);}
  finally{updateOperation=false;busy=false;Refresh();checkButton.IsEnabled=true;if(latestRelease!=null){downloadButton.IsEnabled=true;installButton.IsEnabled=true;}}
 }
}
}
