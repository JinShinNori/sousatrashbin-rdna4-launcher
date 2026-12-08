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
  var page=Page("Updates","Unofficial launcher for SousaTrashBin’s AMD runtime. Downloads come directly from that repository’s GitHub releases.");
  var prefs=Config.Read(Path.Combine(root,"dashboard.ini"));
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
  ButtonRow(page,"Open GitHub releases",()=>Process.Start(Updates.Page));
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
  var export=new Button{Content="Export saves to ZIP",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12)};export.Click+=async(s,e)=>await ExportSelectedSave();saves.Children.Add(export);
  var import=new Button{Content="Import saves from ZIP",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12)};import.Click+=async(s,e)=>await ImportSelectedSave();saves.Children.Add(import);
  saves.Children.Add(new TextBlock{Text="Close the game first. Import accepts ZIPs exported by this launcher, verifies file checksums, and preserves the complete previous storage in launcher-backups. It does not convert saves between incompatible builds.",TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),Margin=new Thickness(0,0,0,18)});
  var importFolder=new Button{Content="Import save folder from another launcher",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12)};importFolder.Click+=async(s,e)=>await ImportSaveFolder();saves.Children.Add(importFolder);
  var importArchive=new Button{Content="Import save ZIP from another launcher",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12)};importArchive.Click+=async(s,e)=>await ImportSaveArchive();saves.Children.Add(importArchive);
  saves.Children.Add(new TextBlock{Text="For saves from a different launcher (Bogdy, dilih, etc.) that wasn't exported from here: pick that other launcher's save folder or ZIP directly, no manifest needed. Either one replaces this installation's saves and keeps a backup, the same as above.",TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240))});
  FindSaves();TrainerPage();
 }
 string SelectedSave(){if(saveLocations.SelectedItem==null)throw new Exception("No save folder selected. Launch this runtime once to create its storage.");return (string)saveLocations.SelectedItem;}
 void FindSaves(){saveLocations.ItemsSource=Updates.SaveFolders(root);if(saveLocations.Items.Count>0)saveLocations.SelectedIndex=0;else saveInfo.Text="No data/<title>/storage folder found in this Larp installation. Choose the correct runtime folder at the top and click Load.";}
 void DescribeSaves(){if(saveLocations.SelectedItem==null)return;string path=(string)saveLocations.SelectedItem;var files=new DirectoryInfo(path).GetFiles();saveInfo.Text=files.Length+" files at this storage root. Subfolders are included when you open it."+(files.Length>0?"\nLatest file change: "+files.Max(f=>f.LastWriteTime).ToString("g"):"")+"\n"+path;}
 void StoreUpdatePreferences(){string path=Path.Combine(root,"dashboard.ini");Config.Write(path,Config.Patch(File.Exists(path)?File.ReadAllText(path):"",new Dictionary<string,string>{{"updates/auto_check",autoCheck.IsChecked==true?"true":"false"},{"updates/experimental",experimental.IsChecked==true?"true":"false"}}));}
 void InitUpdateChecks(string[] args){
  window.Closing+=(s,e)=>{if(updateOperation){e.Cancel=true;MessageBox.Show(window,"Wait for the current operation to finish before closing.","Update in progress");}};
  window.Closed+=(s,e)=>{if(updateTray!=null)updateTray.Dispose();};
  if(args.Contains("--preview")||args.Contains("--progress-test")||args.Contains("--no-update-check"))return;
  window.Loaded+=async(s,e)=>{if(autoCheck!=null&&autoCheck.IsChecked==true){await CheckUpdates(false);await CheckTrainerUpdates(false);}};
  updateTimer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(30)};updateTimer.Tick+=async(s,e)=>{if(autoCheck!=null&&autoCheck.IsChecked==true&&!busy){await CheckUpdates(false);await CheckTrainerUpdates(false);}};updateTimer.Start();
 }
 async Task CheckUpdates(bool manual){
  if(checkingUpdate||busy)return;checkingUpdate=true;int epoch=updateEpoch;string folder=root;bool include=experimental.IsChecked==true;
  checkButton.IsEnabled=false;updateNotice.Text="Checking GitHub releases…";if(bannerUpdate!=null)bannerUpdate.Text="Current version: checking for updates…";downloadBar.IsIndeterminate=true;
  try{
   var releases=await Updates.Fetch();if(epoch!=updateEpoch)return;
   var release=releases.FirstOrDefault(r=>include||!r.Experimental);if(release==null)throw new Exception("No unambiguous Windows update ZIP found. Open the releases page to review packages.");
   string state=await Task.Run(()=>Updates.CompareCatalog(folder,release,releases));if(epoch!=updateEpoch)return;
   latestRelease=release;downloadedArchive=null;SetDashboardRelease(state,release);
   if(bannerUpdate!=null){bannerUpdate.Text=state=="current"?"Current version: Latest · "+release.Tag:state=="update"?"● Update available · "+release.Tag+" — open Updates":state=="ahead"?"Current version: newer than latest release":"Current version: unverified · Latest: "+release.Tag;bannerUpdate.Visibility=Visibility.Visible;}
   updateNotice.Text=state=="current"?"You’re up to date.":state=="update"?"Update available: "+release.Tag:state=="ahead"?"Your installed version is newer than this release.":"Latest release: "+release.Tag+" — installed EXE differs; review before replacing.";
   releaseInfo.Text="Installed: "+Updates.Installed(folder)+"\nLatest: "+release.Tag+" · "+release.Published.ToLocalTime().ToString("g")+"\n"+release.AssetName+" · "+(release.Size/1048576.0).ToString("F1")+" MB";
   bool verified=!string.IsNullOrEmpty(release.Digest)&&System.Text.RegularExpressions.Regex.IsMatch(release.Digest,@"^sha256:[0-9a-fA-F]{64}$");downloadButton.IsEnabled=verified;installButton.IsEnabled=verified&&state!="current"&&state!="ahead";
   if(state=="update"){status.Text="Update available: "+release.Tag+". Open Updates to download or install.";window.Title="SousaTrashBIN RDNA4 AMD — update available";if(!manual&&notifiedTag!=release.Tag){notifiedTag=release.Tag;if(updateTray==null){updateTray=new System.Windows.Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Information,Text="SousaTrashBIN RDNA4 AMD",Visible=true};updateTray.BalloonTipClicked+=(s,e)=>{window.Activate();tabs.SelectedIndex=notificationPage;};}notificationPage=8;updateTray.ShowBalloonTip(7000,"SousaTrashBIN RDNA4 AMD update",release.Tag+" is available. Open Updates to review and install.",System.Windows.Forms.ToolTipIcon.Info);}}
  }catch(Exception ex){if(epoch==updateEpoch){updateNotice.Text="Update check unavailable: "+ex.Message;if(bannerUpdate!=null)bannerUpdate.Text="Current version: update check unavailable — try Updates";if(manual)status.Text="Couldn’t check GitHub. Your installation is unchanged.";}}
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
