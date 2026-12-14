using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

namespace LarpDashboard {
public static class RuntimeRepair {
 public static readonly string[] Files={"bin/D3D12/D3D12Core.dll","bin/D3D12/d3d12SDKLayers.dll","bin/SDL3.dll"};
 public static string[] Missing(string root){return Files.Where(p=>!File.Exists(Updates.Inside(root,p))).ToArray();}
 public static async Task<Release> FindPackage(string root){
  string installed=Updates.Hash(Updates.Inside(root,"bin/larp.exe"));
  var history=await Updates.Fetch();var match=history.FirstOrDefault(r=>r.ExeHash==installed);
  if(match==null)throw new Exception("Cannot verify an official release matching this runtime EXE. Repair aborted. Use the matching FULL package manually.");
  string json;using(var c=Updates.Client()){c.Headers[HttpRequestHeader.Accept]="application/json";json=await c.DownloadStringTaskAsync(new Uri(Updates.ApiBase+"/releases/tags/"+Uri.EscapeDataString(match.Tag)));}
  var item=(Dictionary<string,object>)new JavaScriptSerializer{MaxJsonLength=8*1024*1024}.DeserializeObject(json);
  var assets=((object[])item["assets"]).Cast<Dictionary<string,object>>().Where(a=>System.Text.RegularExpressions.Regex.IsMatch((string)a["name"],@"windows.*FULL\.zip$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToArray();
  if(assets.Length!=1)throw new Exception("No unique matching FULL package found.");var a1=assets[0];
  string digest=a1.ContainsKey("digest")?a1["digest"] as string:null;if(string.IsNullOrEmpty(digest)){string h=Updates.NotesHash(item.ContainsKey("body")?item["body"] as string:null,(string)a1["name"]);if(h!=null)digest="sha256:"+h;}
  return new Release{Tag=match.Tag,ExeHash=installed,AssetName=(string)a1["name"],AssetUrl=(string)a1["browser_download_url"],Digest=digest,Size=Convert.ToInt64(a1["size"])};
 }
 public static int Install(string root,Release release,string archive){
  Updates.RequireStopped(root);
  if(release.Digest==null||release.Digest.Length!=71||!release.Digest.StartsWith("sha256:")||Updates.Hash(archive)!=release.Digest.Substring(7).ToLowerInvariant())throw new Exception("Repair archive checksum mismatch.");
  string exe=Updates.Inside(root,"bin/larp.exe");if(Updates.Hash(exe)!=release.ExeHash)throw new Exception("Runtime changed; repair aborted.");
  var plan=new Dictionary<string,byte[]>();
  using(var zip=ZipFile.OpenRead(archive)){
   var engines=zip.Entries.Where(e=>e.FullName.Replace('\\','/').EndsWith("bin/larp.exe",StringComparison.OrdinalIgnoreCase)).ToArray();
   if(engines.Length!=1)throw new Exception("Unexpected FULL package layout.");
   string name=engines[0].FullName.Replace('\\','/');string prefix=name.Substring(0,name.Length-12);
   using(var sha=System.Security.Cryptography.SHA256.Create())using(var stream=engines[0].Open())if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant()!=release.ExeHash)throw new Exception("FULL package does not match the installed runtime.");
   foreach(string relative in Missing(root)){
    var entries=zip.Entries.Where(e=>e.FullName.Replace('\\','/').Equals(prefix+relative,StringComparison.OrdinalIgnoreCase)).ToArray();
    if(entries.Length!=1||entries[0].Length==0||entries[0].Length>32*1024*1024)throw new Exception("Required dependency missing or invalid in FULL package: "+relative);
    using(var stream=entries[0].Open())using(var bytes=new MemoryStream()){stream.CopyTo(bytes);plan.Add(Updates.Inside(root,relative),bytes.ToArray());}
   }
  }
  var created=new List<string>();try{
   foreach(var entry in plan){Updates.RequireStopped(root);Directory.CreateDirectory(Path.GetDirectoryName(entry.Key));using(var output=new FileStream(entry.Key,FileMode.CreateNew,FileAccess.Write)){created.Add(entry.Key);output.Write(entry.Value,0,entry.Value.Length);}}
  }catch{foreach(string path in created)File.Delete(path);throw;}
  return created.Count;
 }
}
partial class Launcher {
 void AddRepairOption(StackPanel page){
  page.Children.Add(new TextBlock{Text="Runtime dependencies",FontSize=18,Margin=new Thickness(0,24,0,10)});
  var info=new TextBlock{Text="Check Agility SDK and SDL3 files. Repair downloads the matching official FULL package and restores missing files only. Existing DLLs, EXE, saves, settings and mods are preserved.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)};page.Children.Add(info);
  var button=new Button{Content="Check / repair missing runtime files",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12)};page.Children.Add(button);
  button.Click+=async(s,e)=>{
   try{RequireIdle();Updates.RequireStopped(root);string[] missing=RuntimeRepair.Missing(root);
    if(missing.Length==0){info.Text="All checked runtime dependencies are present. No files changed.";return;}
    info.Text="Missing: "+string.Join(", ",missing)+". Finding the matching release…";
    updateOperation=true;busy=true;Refresh();button.IsEnabled=false;
    var release=await RuntimeRepair.FindPackage(root);
    if(MessageBox.Show(window,"Restore "+missing.Length+" missing dependencies from "+release.Tag+"? The matching FULL ZIP will be downloaded. Existing files will be kept.","Repair runtime dependencies",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    var archive=await Updates.Download(root,release,(pct,message)=>window.Dispatcher.BeginInvoke(new Action(()=>{info.Text=message;downloadBar.Value=pct;})));
    int count=await Task.Run(()=>RuntimeRepair.Install(root,release,archive));info.Text="Repair complete: "+count+" missing files restored. Restart the game to test.";status.Text=info.Text;
   }catch(Exception ex){info.Text="Repair stopped: "+ex.Message;MessageBox.Show(window,ex.Message,"Repair stopped",MessageBoxButton.OK,MessageBoxImage.Warning);}
   finally{updateOperation=false;busy=false;Refresh();button.IsEnabled=true;}
  };
 }
}
}
