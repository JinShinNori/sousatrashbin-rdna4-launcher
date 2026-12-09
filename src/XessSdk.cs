using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LarpDashboard {
public static class XessSdk {
 static readonly string[] Needed={"libxess.dll","libxess_fg.dll","libxell.dll"};
 public static bool Trusted(string address){Uri u;return Uri.TryCreate(address,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.Host.Equals("github.com",StringComparison.OrdinalIgnoreCase)&&u.AbsolutePath.StartsWith("/intel/xess/releases/download/",StringComparison.OrdinalIgnoreCase)&&string.IsNullOrEmpty(u.UserInfo);}
 public static async Task<Release> Fetch(){
  using(var client=Updates.Client()){
   string json=await client.DownloadStringTaskAsync(new Uri("https://api.github.com/repos/intel/xess/releases/latest"));
   var data=(Dictionary<string,object>)new JavaScriptSerializer{MaxJsonLength=8*1024*1024}.DeserializeObject(json);
   var assets=((object[])data["assets"]).Cast<Dictionary<string,object>>().Where(a=>Regex.IsMatch((string)a["name"],@"^XeSS_SDK_.*\.zip$",RegexOptions.IgnoreCase)).ToArray();
   if(assets.Length!=1)throw new Exception("Could not identify exactly one official XeSS SDK package.");
   var asset=assets[0];string url=(string)asset["browser_download_url"];if(!Trusted(url))throw new Exception("Untrusted XeSS SDK download URL.");
   return new Release{Tag=(string)data["tag_name"],Name=(string)data["name"],Page=(string)data["html_url"],Notes=data["body"] as string??"",Published=DateTime.Parse((string)data["published_at"],null,System.Globalization.DateTimeStyles.AdjustToUniversal),AssetName=(string)asset["name"],AssetUrl=url,Digest=asset.ContainsKey("digest")?asset["digest"] as string:null,Size=Convert.ToInt64(asset["size"])};
  }
 }
 public static Task<string> Download(string root,Release release,Action<int,string> progress){return Updates.DownloadVerified(root,release,progress,Trusted);}
 public static string Installed(string root){string marker=Path.Combine(root,"bin","xess","sousa-xess-state.txt");return File.Exists(marker)?File.ReadAllText(marker).Trim():null;}
 public static string Install(string root,Release release,string archive,Action<int,string> progress){
  if(release.Digest==null||!Regex.IsMatch(release.Digest,@"^sha256:[a-fA-F0-9]{64}$")||Updates.Hash(archive)!=release.Digest.Substring(7).ToLowerInvariant())throw new Exception("XeSS SDK archive checksum mismatch.");
  string xess=Updates.Inside(root,"bin/xess");Directory.CreateDirectory(xess);
  var found=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
  using(var zip=ZipFile.OpenRead(archive)){
   foreach(var entry in zip.Entries){
    string full=entry.FullName.Replace('\\','/');if(full.EndsWith("/"))continue;
    string name=Path.GetFileName(full);if(!Needed.Contains(name,StringComparer.OrdinalIgnoreCase)||found.ContainsKey(name))continue;
    if(((entry.ExternalAttributes>>16)&0xF000)==0xA000||(entry.ExternalAttributes&0x400)!=0)throw new Exception("Archive links are unsupported.");
    if(entry.Length==0||entry.Length>256L*1024*1024)throw new Exception("XeSS DLL "+name+" is missing or unexpectedly large.");
    found[name]=entry;
   }
   foreach(string name in Needed)if(!found.ContainsKey(name))throw new Exception("XeSS SDK package is missing "+name+".");
   int i=0;
   foreach(string name in Needed){
    string target=Updates.Inside(xess,name),part=target+".part";
    using(var input=found[name].Open())using(var output=File.Create(part))input.CopyTo(output);
    if(File.Exists(target))File.Delete(target);File.Move(part,target);
    progress(++i*100/Needed.Length,"Installed "+name);
   }
  }
  Updates.Inside(xess,"sousa-xess-state.txt");File.WriteAllText(Path.Combine(xess,"sousa-xess-state.txt"),release.Tag);
  progress(100,"XeSS SDK installed.");
  return xess;
 }
}
partial class Launcher {
 async Task PromptXessInstallIfMissing(){
  if(busy||File.Exists(Path.Combine(root,"bin","xess","libxess.dll")))return;
  if(MessageBox.Show(window,"XeSS needs Intel's own SDK DLLs, which aren't installed yet (bin\\xess). Download and install them now from github.com/intel/xess?","XeSS SDK needed",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.Yes)!=MessageBoxResult.Yes)return;
  try{
   RequireIdle();busy=true;Refresh();status.Text="Checking the latest XeSS SDK release…";
   var release=await XessSdk.Fetch();
   if(MessageBox.Show(window,"Download and install Intel XeSS SDK "+release.Tag+" ("+(release.Size/1048576.0).ToString("N1")+" MB) from github.com/intel/xess? Only the XeSS DLLs are extracted into bin\\xess.","Install XeSS SDK",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   var archive=await XessSdk.Download(root,release,(pct,message)=>window.Dispatcher.BeginInvoke(new Action(()=>status.Text=message)));
   string folder=await Task.Run(()=>XessSdk.Install(root,release,archive,(pct,message)=>window.Dispatcher.BeginInvoke(new Action(()=>status.Text=message))));
   status.Text="XeSS SDK "+release.Tag+" installed in "+folder+".";
  }catch(Exception ex){status.Text="XeSS SDK install stopped: "+ex.Message;MessageBox.Show(window,ex.Message,"XeSS SDK install stopped",MessageBoxButton.OK,MessageBoxImage.Warning);}
  finally{busy=false;Refresh();}
 }
 void AddXessOption(StackPanel page){
  page.Children.Add(new TextBlock{Text="What is XeSS?",FontSize=18,Margin=new Thickness(0,24,0,6)});
  page.Children.Add(new TextBlock{Text="Intel's own upscaler and frame-smoother. Upscaler: renders at a lower size then sharpens it back up, so you get more FPS. Frame generation: your GPU invents extra frames in between real ones, so motion looks smoother (up to 4x) at the cost of a tiny bit of input delay. Pick 'xess' as the Upscaler and/or Frame generator above, then make sure the files below are installed.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10),Foreground=new SolidColorBrush(Color.FromRgb(232,222,240))});
  page.Children.Add(new TextBlock{Text="Install the XeSS files",FontSize=15,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)});
  var info=new TextBlock{Text="One click below downloads Intel's own official XeSS release from github.com/intel/xess (checked against Intel's own published SHA-256, so it can't be tampered with) and drops only the 3 files the game needs (libxess.dll, libxess_fg.dll, libxell.dll) into bin\\xess. Nothing else on your PC is touched. You only need to do this once.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)};page.Children.Add(info);
  var bar=new ProgressBar{Height=8,BorderThickness=new Thickness(0),Minimum=0,Maximum=100,Foreground=new SolidColorBrush(Color.FromRgb(255,160,161)),Background=new SolidColorBrush(Color.FromRgb(80,46,72)),Margin=new Thickness(0,0,0,12),Visibility=Visibility.Collapsed};page.Children.Add(bar);
  var button=new Button{Content="Download && install XeSS SDK",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12)};page.Children.Add(button);
  button.Click+=async(s,e)=>{
   try{
    RequireIdle();
    string already=XessSdk.Installed(root);
    bar.Visibility=Visibility.Visible;bar.Value=0;info.Text="Checking the latest XeSS SDK release…";
    busy=true;Refresh();button.IsEnabled=false;
    var release=await XessSdk.Fetch();
    if(already==release.Tag){info.Text="XeSS SDK "+release.Tag+" is already installed in bin\\xess.";return;}
    if(MessageBox.Show(window,"Download and install Intel XeSS SDK "+release.Tag+" ("+(release.Size/1048576.0).ToString("N1")+" MB) from github.com/intel/xess? Only the XeSS DLLs are extracted into bin\\xess.","Install XeSS SDK",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    var archive=await XessSdk.Download(root,release,(pct,message)=>window.Dispatcher.BeginInvoke(new Action(()=>{info.Text=message;bar.Value=pct;})));
    string folder=await Task.Run(()=>XessSdk.Install(root,release,archive,(pct,message)=>window.Dispatcher.BeginInvoke(new Action(()=>{info.Text=message;bar.Value=pct;}))));
    info.Text="XeSS SDK "+release.Tag+" installed in "+folder+". Pick XeSS as the upscaler on this page, then Save.";status.Text=info.Text;
   }catch(Exception ex){info.Text="XeSS SDK install stopped: "+ex.Message;MessageBox.Show(window,ex.Message,"XeSS SDK install stopped",MessageBoxButton.OK,MessageBoxImage.Warning);}
   finally{busy=false;Refresh();button.IsEnabled=true;}
  };
 }
}
}
