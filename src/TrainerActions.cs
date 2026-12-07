using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LarpDashboard {
partial class Launcher {
 sealed class TrainerUi {public string Id,Name;public Release Latest;public TextBlock Status;public Button Install,Check,Uninstall;public ProgressBar Progress;public bool Checking;}
 readonly Dictionary<string,TrainerUi> trainerCards=new Dictionary<string,TrainerUi>();
 readonly HashSet<string> trainerNotified=new HashSet<string>();
 void TrainerActions(StackPanel card,string id,string name){
  string version=Trainers.Version(root,id);var ui=new TrainerUi{Id=id,Name=name,Status=new TextBlock{Text=version==null?(Trainers.Detected(root,id)?"Installed files detected; version not yet recorded.":"Not installed."):"Installed: "+version,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)}};
  ui.Progress=new ProgressBar{Height=6,Minimum=0,Maximum=100,BorderThickness=new Thickness(0),Foreground=new SolidColorBrush(Color.FromRgb(255,160,161)),Background=new SolidColorBrush(Color.FromRgb(80,46,72)),Margin=new Thickness(0,0,0,12)};
  ui.Check=new Button{Content="Check for updates",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,10)};ui.Check.Click+=async(s,e)=>await CheckTrainer(ui,false);
  ui.Install=new Button{Content="Install / update",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,10)};ui.Install.Click+=async(s,e)=>await InstallTrainer(ui);
  ui.Uninstall=new Button{Content="Uninstall",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,10)};ui.Uninstall.Click+=async(s,e)=>await UninstallTrainer(ui);
  trainerCards[id]=ui;card.Children.Add(ui.Status);card.Children.Add(ui.Check);card.Children.Add(ui.Install);card.Children.Add(ui.Uninstall);card.Children.Add(ui.Progress);
 }
 async Task CheckTrainer(TrainerUi ui,bool notify){
  if(ui.Checking||busy)return;ui.Checking=true;ui.Check.IsEnabled=false;int epoch=updateEpoch;string folder=root;ui.Status.Text="Checking official release…";
  try{
   var release=await Trainers.Fetch(ui.Id);if(epoch!=updateEpoch)return;ui.Latest=release;
   string installed=await Task.Run(()=>Trainers.Version(folder,ui.Id));if(epoch!=updateEpoch)return;
   ui.Status.Text=installed==release.Tag?"Up to date: "+installed:installed!=null?"Installed: "+installed+" · Latest: "+release.Tag:Trainers.Detected(folder,ui.Id)?"Files detected; latest official release: "+release.Tag:"Available: "+release.Tag;
   if(notify&&Trainers.IsNewer(folder,ui.Id,release)&&trainerNotified.Add(ui.Id+"/"+release.Tag)){
    status.Text=ui.Name+" update available: "+release.Tag+". Open Trainers to install.";window.Title="SousaTrashBIN RDNA4 AMD — trainer update available";notificationPage=10;
    if(updateTray==null){updateTray=new System.Windows.Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Information,Text="SousaTrashBIN RDNA4 AMD",Visible=true};updateTray.BalloonTipClicked+=(s,e)=>{window.Activate();tabs.SelectedIndex=notificationPage;};}
    updateTray.ShowBalloonTip(7000,ui.Name+" update",release.Tag+" is available. Open Trainers to install.",System.Windows.Forms.ToolTipIcon.Info);
   }
  }catch(Exception ex){if(epoch==updateEpoch)ui.Status.Text="Check unavailable: "+ex.Message;}
  finally{ui.Checking=false;ui.Check.IsEnabled=!busy;}
 }
 async Task CheckTrainerUpdates(bool manual){foreach(var card in trainerCards.Values.ToArray())if(manual||Trainers.Detected(root,card.Id))await CheckTrainer(card,!manual);}
 async Task InstallTrainer(TrainerUi ui){
  string folder=root;string id=ui.Id;
  try{
   RequireIdle();if(UltimateChanged||fields.Any(f=>(string)f.Box.SelectedItem!=f.Initial))throw new Exception("Save or reload your pending settings before installing a trainer.");
   busy=updateOperation=true;Refresh();ui.Install.IsEnabled=ui.Check.IsEnabled=false;ui.Progress.IsIndeterminate=true;ui.Status.Text="Finding the official Larp-compatible release…";
   var release=ui.Latest??await Trainers.Fetch(id);ui.Latest=release;ui.Progress.IsIndeterminate=false;
   string archive=await Trainers.Download(folder,id,release,(percent,message)=>window.Dispatcher.BeginInvoke(new Action(()=>{ui.Progress.Value=percent;ui.Status.Text=message;})));
   Updates.RequireStopped(folder);ui.Progress.Value=0;ui.Status.Text="Backing up existing trainer files…";
   string backup=await Task.Run(()=>Trainers.Install(folder,id,release,archive,(percent,message)=>window.Dispatcher.BeginInvoke(new Action(()=>{ui.Progress.Value=percent;ui.Status.Text=message;}))));
   busy=updateOperation=false;Load();tabs.SelectedIndex=10;status.Text="Installed "+ui.Name+" "+release.Tag+". Restart the game to load it.";
   MessageBox.Show(window,"Installed "+ui.Name+" "+release.Tag+".\nBackup: "+backup+"\n\n"+(id=="kerosene"?"Open with F5 on Larp.":"Default key: F7. Change Menyoo’s key if it conflicts with Larp’s first-person toggle."),"Trainer installation complete");
  }catch(Exception ex){ui.Progress.IsIndeterminate=false;ui.Status.Text="Installation stopped: "+ex.Message;status.Text="Trainer installation stopped. Review the message.";MessageBox.Show(window,ex.Message,"Trainer installation stopped",MessageBoxButton.OK,MessageBoxImage.Warning);}
  finally{busy=updateOperation=false;Refresh();ui.Check.IsEnabled=ui.Install.IsEnabled=true;}
 }
}
}
