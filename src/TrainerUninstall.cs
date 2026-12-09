using System;using System.IO;using System.Linq;using System.Threading.Tasks;using System.Windows;
namespace LarpDashboard {
public static partial class Trainers {
 public static bool Recognized(string root,string id){
  Repo(id);string file=MainFile(root,id);if(!File.Exists(file))return false;
  return Version(root,id)!=null||Updates.Hash(file)==(id=="menyoo"?"ae90326b4cc66ef9bd738a4f941c5f13d9016f27140b071d3bde2f617f39257b":"3ea227c25c55d3eb5fb65ed38c0657f13d6c0f53339a688e9f650a565efb15a7");
 }
 public static string Uninstall(string root,string id){
  Repo(id);Updates.RequireStopped(root);string file=MainFile(root,id);Updates.Inside(root,Rel(root,file));
  if(!File.Exists(file))throw new Exception("Trainer binary is already absent. Saved settings are kept.");
  if(!Recognized(root,id))throw new Exception("Cannot verify this trainer binary. Nothing was removed. Reinstall through this launcher to record its version first.");
  string backup=Updates.Inside(root,Updates.Home+"/Backups/uninstall-"+id+"-"+Guid.NewGuid().ToString("N"));
  string destination=Updates.Inside(backup,Rel(root,file));Directory.CreateDirectory(Path.GetDirectoryName(destination));
  string chain=null,target=null;
  if(id=="menyoo"){
   string candidate=Updates.Inside(root,"bin/dxgi_chain.dll");
   if(File.Exists(Updates.Inside(root,"bin/menyooStuff/.menyoo_chained_from_thirdparty_dxgi"))&&File.Exists(candidate)){chain=candidate;target=file;}
   else if(File.Exists(Updates.Inside(root,"bin/menyooStuff/.menyoo_chained_from_ultrawide"))&&File.Exists(candidate)){chain=candidate;target=Updates.Inside(root,"bin/ultrawide/dxgi.dll");if(File.Exists(target))throw new Exception("Ultrawide DXGI target already exists. Resolve this conflict before uninstalling.");}
  }
  Updates.RequireStopped(root);File.Move(file,destination);
  try{if(chain!=null){Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(chain,target,false);}File.WriteAllText(Path.Combine(backup,"README.txt"),"Uninstalled "+id+" by moving its verified binary here. Settings/assets retained. Shared ViceHook/XInput loaders retained for other mods. Restore only while the game is closed.\r\nOriginal binary: "+file+(chain==null?"":"\r\nRestored chained proxy from: "+chain));}
  catch{if(chain!=null&&File.Exists(target)&&Updates.Hash(target)==Updates.Hash(chain))File.Delete(target);File.Move(destination,file);throw;}
  return backup;
 }
}
partial class Launcher {
 async Task UninstallTrainer(TrainerUi ui){
  try{RequireIdle();Updates.RequireStopped(root);
   if(MessageBox.Show(window,"Uninstall "+ui.Name+" from this installation? Its verified trainer binary will be moved to a backup. Settings and assets are kept. Shared loaders are kept for other mods; an explicitly marked chained DXGI mod is restored.","Uninstall trainer",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   string folder=root;busy=updateOperation=true;Refresh();ui.Uninstall.IsEnabled=false;
   string backup=await Task.Run(()=>Trainers.Uninstall(folder,ui.Id));busy=updateOperation=false;Load();tabs.SelectedIndex=10;status.Text=ui.Name+" uninstalled. Backup: "+backup;
  }catch(Exception ex){MessageBox.Show(window,ex.Message,"Uninstall stopped",MessageBoxButton.OK,MessageBoxImage.Warning);}
  finally{busy=updateOperation=false;Refresh();ui.Uninstall.IsEnabled=true;}
 }
}
}
