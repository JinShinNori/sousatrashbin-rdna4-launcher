using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LarpDashboard {
partial class Launcher {
 async Task ExportSelectedSave(){
  try{
   RequireIdle();string storage=SelectedSave();string destination;
   using(var dialog=new System.Windows.Forms.SaveFileDialog{Filter="Save backup ZIP|*.zip",DefaultExt="zip",AddExtension=true,OverwritePrompt=true,FileName="Larp-saves-"+new DirectoryInfo(storage).Parent.Name+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip"}){if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;destination=dialog.FileName;}
   busy=updateOperation=true;Refresh();status.Text="Exporting save storage…";
   await Task.Run(()=>SaveTransfer.Export(root,storage,destination));status.Text="Save export created: "+destination;
  }catch(Exception ex){MessageBox.Show(window,ex.Message,"Save export stopped",MessageBoxButton.OK,MessageBoxImage.Warning);status.Text="Save export stopped.";}
  finally{busy=updateOperation=false;Refresh();}
 }
 async Task ImportSelectedSave(){
  try{
   RequireIdle();string storage=SelectedSave();string archive;
   using(var dialog=new System.Windows.Forms.OpenFileDialog{Filter="Launcher save-export ZIP|*.zip",Title="Choose a save ZIP exported by this launcher"}){if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;archive=dialog.FileName;}
   busy=updateOperation=true;Refresh();status.Text="Checking save archive…";var info=await Task.Run(()=>SaveTransfer.Inspect(archive));
   if(!string.Equals(info.Title,new DirectoryInfo(storage).Parent.Name,StringComparison.OrdinalIgnoreCase))throw new Exception("This export is for another game title. It cannot be imported here.");
   if(MessageBox.Show(window,"Import "+info.Files+" files into:\n"+storage+"\n\nYour current save storage will be moved to a backup first. The imported archive replaces this installation’s save storage. Saves from incompatible builds are not converted.\n\nContinue?","Confirm save import",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){status.Text="Save import cancelled. Current saves are unchanged.";return;}
   status.Text="Importing saves and backing up current storage…";string backup=await Task.Run(()=>SaveTransfer.Import(root,storage,archive,info));FindSaves();status.Text="Save import complete. Previous saves: "+backup;
   MessageBox.Show(window,"Import complete. Your previous save storage is preserved at:\n"+backup,"Save import complete");
  }catch(Exception ex){MessageBox.Show(window,ex.Message,"Save import stopped",MessageBoxButton.OK,MessageBoxImage.Warning);status.Text="Save import stopped. Review the message before launching.";}
  finally{busy=updateOperation=false;Refresh();}
 }
 // For saves coming from another Larp-based launcher (Bogdy, dilih, etc.) that didn't export through
 // this launcher's own ZIP format: just point at that other launcher's save folder and go.
 async Task ImportSaveFolder(){
  try{
   RequireIdle();var containers=SaveTransfer.ContainerSaveFolders(root);
   if(containers.Count==0){MessageBox.Show(window,"No save folder was found for this installation yet. Run the game once first.","Import save folder",MessageBoxButton.OK,MessageBoxImage.Information);return;}
   string container=containers[0];string source;
   using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description="Select the OTHER launcher's save folder (the one containing Player~, SARC####~, SettingsProfileSettings~ folders)"}){
    if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;source=dialog.SelectedPath;
   }
   if(MessageBox.Show(window,"Import saves from:\n"+source+"\n\ninto:\n"+container+"\n\nYour current saves here will be moved to a backup first, then replaced by the ones you picked. Continue?","Confirm save import",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){status.Text="Save import cancelled. Current saves are unchanged.";return;}
   busy=updateOperation=true;Refresh();status.Text="Importing saves and backing up current ones…";
   string backup=await Task.Run(()=>SaveTransfer.ImportFolder(root,container,source));FindSaves();status.Text="Save import complete. Previous saves: "+backup;
   MessageBox.Show(window,"Import complete. Your previous saves are preserved at:\n"+backup,"Save import complete");
  }catch(Exception ex){MessageBox.Show(window,ex.Message,"Save import stopped",MessageBoxButton.OK,MessageBoxImage.Warning);status.Text="Save import stopped. Review the message before launching.";}
  finally{busy=updateOperation=false;Refresh();}
 }
 // For a save ZIP made by a different launcher (its own "export saves", or just a hand-made ZIP of its
 // save folder) — no manifest from this launcher required, unlike ImportSelectedSave above.
 async Task ImportSaveArchive(){
  try{
   RequireIdle();var containers=SaveTransfer.ContainerSaveFolders(root);
   if(containers.Count==0){MessageBox.Show(window,"No save folder was found for this installation yet. Run the game once first.","Import save ZIP",MessageBoxButton.OK,MessageBoxImage.Information);return;}
   string container=containers[0];string archive;
   using(var dialog=new System.Windows.Forms.OpenFileDialog{Filter="ZIP files|*.zip",Title="Choose the OTHER launcher's save ZIP"}){if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;archive=dialog.FileName;}
   if(MessageBox.Show(window,"Import saves from:\n"+archive+"\n\ninto:\n"+container+"\n\nYour current saves here will be moved to a backup first, then replaced by the ones in this ZIP. Continue?","Confirm save import",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){status.Text="Save import cancelled. Current saves are unchanged.";return;}
   busy=updateOperation=true;Refresh();status.Text="Reading ZIP and backing up current saves…";
   string backup=await Task.Run(()=>SaveTransfer.ImportArchiveFolder(root,container,archive));FindSaves();status.Text="Save import complete. Previous saves: "+backup;
   MessageBox.Show(window,"Import complete. Your previous saves are preserved at:\n"+backup,"Save import complete");
  }catch(Exception ex){MessageBox.Show(window,ex.Message,"Save import stopped",MessageBoxButton.OK,MessageBoxImage.Warning);status.Text="Save import stopped. Review the message before launching.";}
  finally{busy=updateOperation=false;Refresh();}
 }
 void TrainerPage(){
  trainerCards.Clear();var trainers=Page("Trainers","Documented Larp-compatible options. File detection does not prove that a trainer loaded successfully in-game.");
  var allChecks=new Button{Content="Check trainer releases for updates",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,16)};allChecks.Click+=async(s,e)=>await CheckTrainerUpdates(true);trainers.Children.Add(allChecks);
  TrainerCard(trainers,"menyoo","Menyoo DX12","Universal DX12 menu with player, vehicle, wardrobe, world, cash and experimental co-op tools.",
   "Install / update downloads the official package and runs its installer for this Larp engine. Existing files are backed up and your configuration is kept. Default F7 conflicts with Larp’s first-person toggle; choose another key in Menyoo’s settings/config.",
   "https://github.com/joeplenty/menyoo-dx12/releases");
  TrainerCard(trainers,"kerosene","Kerosene — Larp package","ViceHook-based trainer with vehicle spawning, bodyguards, player/world tools and controller navigation.",
   "Install / update selects the official Larp package and installs its loader, ViceHook and trainer assets. Your settings and Larp EXE are kept. Current v0.9.1-alpha opens with F5, or RB + D-pad Left. Compatibility is documented for Larp/CNF and AMD forks; this exact Sousa build has not been playtested here.",
   "https://github.com/ACDevkit/Kerosene/releases");
  trainers.Children.Add(new TextBlock{Text="Both trainers use RB + D-pad Left by default. Adjust their hotkeys if you install both. Installation requires the game to be closed and does not replace your Larp EXE.",TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),Margin=new Thickness(0,0,0,14)});
  ButtonRow(trainers,"Open this installation’s mods folder",()=>OpenFolder("mods"));
 }
 void TrainerCard(StackPanel page,string id,string title,string description,string instructions,string url){
  var content=new StackPanel();content.Children.Add(new TextBlock{Text=title,FontSize=20,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,9)});
  content.Children.Add(new TextBlock{Text=description,TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(232,222,240)),Margin=new Thickness(0,0,0,12)});
  content.Children.Add(new TextBlock{Text=instructions,TextWrapping=TextWrapping.Wrap,FontSize=14,Margin=new Thickness(0,0,0,15)});
  TrainerActions(content,id,title);
  ButtonRow(content,"Open official releases",()=>Process.Start(url));
  page.Children.Add(new Border{Child=content,Padding=new Thickness(20),Background=new SolidColorBrush(Color.FromArgb(220,48,15,66)),CornerRadius=new CornerRadius(14),Margin=new Thickness(0,0,0,16)});
 }
}
}
