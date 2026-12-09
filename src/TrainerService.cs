using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml.Linq;

namespace LarpDashboard {
public static partial class Trainers {
 public static string Repo(string id){if(id=="menyoo")return "joeplenty/menyoo-dx12";if(id=="kerosene")return "ACDevkit/Kerosene";throw new Exception("Unknown trainer.");}
 public static string MainFile(string root,string id){return Updates.Inside(root,id=="menyoo"?"bin/dxgi.dll":"mods/Kerosene.asi");}
 public static bool Detected(string root,string id){return File.Exists(MainFile(root,id))&&(id!="menyoo"||Recognized(root,id));}
 public static bool Trusted(string id,string address){Uri u;return Uri.TryCreate(address,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.Host.Equals("github.com",StringComparison.OrdinalIgnoreCase)&&u.AbsolutePath.StartsWith("/"+Repo(id)+"/releases/download/",StringComparison.OrdinalIgnoreCase)&&string.IsNullOrEmpty(u.UserInfo);}
 public static async Task<Release> Fetch(string id){
  using(var client=Updates.Client()){
   string json=await client.DownloadStringTaskAsync("https://api.github.com/repos/"+Repo(id)+"/releases/latest");var data=(Dictionary<string,object>)new JavaScriptSerializer{MaxJsonLength=8*1024*1024}.DeserializeObject(json);
   var assets=((object[])data["assets"]).Cast<Dictionary<string,object>>().Where(a=>id=="menyoo"?Regex.IsMatch((string)a["name"],@"^Menyoo-DX12-.*-Windows-x64\.zip$",RegexOptions.IgnoreCase):Regex.IsMatch((string)a["name"],@"^Kerosene-.*-larp\.zip$",RegexOptions.IgnoreCase)).ToArray();
   if(assets.Length!=1)throw new Exception("Could not identify exactly one official Larp-compatible package.");var asset=assets[0];string url=(string)asset["browser_download_url"];if(!Trusted(id,url))throw new Exception("Untrusted trainer download URL.");
   return new Release{Tag=(string)data["tag_name"],Name=(string)data["name"],Page=(string)data["html_url"],Notes=data["body"] as string??"",Published=DateTime.Parse((string)data["published_at"]),AssetName=(string)asset["name"],AssetUrl=url,Digest=asset.ContainsKey("digest")?asset["digest"] as string:null,Size=Convert.ToInt64(asset["size"])};
  }
 }
 public static Task<string> Download(string root,string id,Release release,Action<int,string> progress){return Updates.DownloadVerified(root,release,progress,url=>Trusted(id,url));}
 public static string Version(string root,string id){
  string file=Updates.State(root,"trainer-install-state.xml");if(!File.Exists(file)||!File.Exists(MainFile(root,id)))return null;
  try{var entry=XDocument.Load(file).Root.Elements("trainer").FirstOrDefault(e=>(string)e.Attribute("id")==id);return entry!=null&&(string)entry.Attribute("hash")==Updates.Hash(MainFile(root,id))?(string)entry.Attribute("tag"):null;}catch{return null;}
 }
 public static bool IsNewer(string root,string id,Release release){if(Version(root,id)==null)return false;try{var entry=XDocument.Load(Updates.State(root,"trainer-install-state.xml")).Root.Elements("trainer").First(e=>(string)e.Attribute("id")==id);return (string)entry.Attribute("tag")!=release.Tag&&release.Published.ToUniversalTime()>DateTime.Parse((string)entry.Attribute("published")).ToUniversalTime();}catch{return false;}}
 static List<string> Files(string folder){
  var all=new List<string>();if(!Directory.Exists(folder))return all;
  if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new Exception("Linked trainer folders are unsupported.");
  foreach(string f in Directory.GetFiles(folder)){if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)throw new Exception("Linked trainer files are unsupported.");all.Add(f);}
  foreach(string d in Directory.GetDirectories(folder))all.AddRange(Files(d));return all;
 }
 static string Rel(string root,string path){return path.Substring(root.TrimEnd(Path.DirectorySeparatorChar).Length+1).Replace('\\','/');}
 static string Extract(string root,string id,string archive){
  string folder=Updates.Inside(root,"launcher-downloads/t-"+Guid.NewGuid().ToString("N").Substring(0,10));Directory.CreateDirectory(folder);long total=0;var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  using(var z=ZipFile.OpenRead(archive)){
   string marker=id=="menyoo"?"scripts/install.ps1":"mods/Kerosene.asi";
   var markers=z.Entries.Select(e=>e.FullName.Replace('\\','/')).Where(n=>n.EndsWith(marker,StringComparison.OrdinalIgnoreCase)).ToArray();if(markers.Length!=1)throw new Exception("Unexpected trainer package root.");string prefix=markers[0].Substring(0,markers[0].Length-marker.Length);
   foreach(var entry in z.Entries){
    string full=entry.FullName.Replace('\\','/');if(full.EndsWith("/"))continue;if(!full.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new Exception("Unexpected trainer file outside package root.");string relative=full.Substring(prefix.Length);
    if(!seen.Add(relative)||((entry.ExternalAttributes>>16)&0xF000)==0xA000||(entry.ExternalAttributes&0x400)!=0)throw new Exception("Duplicate or linked trainer package entry.");if(entry.Length>256L*1024*1024||(total+=entry.Length)>512L*1024*1024)throw new Exception("Trainer package is unexpectedly large.");
    string path=Updates.Inside(folder,relative);Directory.CreateDirectory(Path.GetDirectoryName(path));using(var input=entry.Open())using(var output=File.Create(path)){byte[] bytes=new byte[65536];long count=0;int n;while((n=input.Read(bytes,0,bytes.Length))>0){count+=n;if(count>entry.Length)throw new Exception("Invalid trainer archive length.");output.Write(bytes,0,n);}if(count!=entry.Length)throw new Exception("Incomplete trainer archive.");}
   }
  }
  return folder;
 }
 public static string Install(string root,string id,Release release,string archive,Action<int,string> progress){
  Repo(id);Updates.RequireStopped(root);if(id=="menyoo"&&RuntimeRepair.Missing(root).Length>0)throw new Exception("Runtime dependencies are missing. Open Updates and use Check / repair missing runtime files before installing Menyoo.");if(release.Digest==null||!Regex.IsMatch(release.Digest,@"^sha256:[a-fA-F0-9]{64}$")||Updates.Hash(archive)!=release.Digest.Substring(7).ToLowerInvariant())throw new Exception("Trainer archive checksum mismatch.");
  string extracted=Extract(root,id,archive);var packageFiles=Files(extracted);string marker=id=="menyoo"?"scripts/install.ps1":"mods/Kerosene.asi";var markers=packageFiles.Where(p=>Rel(extracted,p).EndsWith(marker,StringComparison.OrdinalIgnoreCase)).ToArray();if(markers.Length!=1)throw new Exception("Unexpected trainer package layout.");
  string relativeMarker=Rel(extracted,markers[0]);string prefix=relativeMarker.Substring(0,relativeMarker.Length-marker.Length);string package=prefix.Length==0?extracted:Updates.Inside(extracted,prefix.TrimEnd('/'));
  string bin=Updates.Inside(root,"bin");if(!File.Exists(Path.Combine(bin,"larp.exe")))throw new Exception("Larp engine executable not found.");
  var before=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var covered=id=="menyoo"?Files(bin):Files(Path.Combine(root,"mods","Kerosene")).Concat(new[]{Path.Combine(bin,"xinput1_4.dll"),Path.Combine(root,"mods","ViceHook.dll"),Path.Combine(root,"mods","Kerosene.asi")}.Where(File.Exists)).ToList();
  string backup=Updates.Inside(root,Updates.Home+"/Backups/"+id+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));Directory.CreateDirectory(backup);
  foreach(string file in covered){string rel=Rel(root,file);Updates.Inside(root,rel);string dest=Updates.Inside(backup,rel);Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(file,dest,false);before[rel]=dest;}
  string engineHash=Updates.Hash(Path.Combine(bin,"larp.exe"));var touched=new List<string>();
  try{
   if(id=="menyoo"){
    if(!File.Exists(Path.Combine(package,"dxgi.dll")))throw new Exception("Official Menyoo proxy is missing.");
    progress(0,"Running the official Menyoo installer…");
    string log=Updates.Inside(root,"logs/trainer-menyoo-install.log");Directory.CreateDirectory(Path.GetDirectoryName(log));
    var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell","v1.0","powershell.exe"),"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \""+Path.Combine(package,"scripts","install.ps1")+"\" -GameDir \""+bin+"\" -SkipBuild"){WorkingDirectory=package,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true};
    using(var process=new Process{StartInfo=start})using(var writer=new StreamWriter(log,false)){object gate=new object();DataReceivedEventHandler output=(s,e)=>{if(e.Data!=null)lock(gate)writer.WriteLine(e.Data);};process.OutputDataReceived+=output;process.ErrorDataReceived+=output;process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();process.WaitForExit();if(process.ExitCode!=0)throw new Exception("Official Menyoo installer failed. See "+log);}
    if(Updates.Hash(Path.Combine(bin,"dxgi.dll"))!=Updates.Hash(Path.Combine(package,"dxgi.dll")))throw new Exception("Menyoo DLL verification failed.");
   }else{
    string incoming=Path.Combine(package,"bin","xinput1_4.dll"),existing=Path.Combine(bin,"xinput1_4.dll");if(!File.Exists(incoming)||!File.Exists(Path.Combine(package,"mods","ViceHook.dll")))throw new Exception("Kerosene Larp loader is missing.");
    if(File.Exists(existing)&&Updates.Hash(existing)!=Updates.Hash(incoming)){
     string tracked=Version(root,id);string contents=System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(existing));if(tracked==null&&!contents.Contains("ViceHook")&&!contents.Contains("ViceHookLoader"))throw new Exception("An unrecognized xinput1_4.dll already exists. It was backed up but left unchanged. Resolve this loader conflict before installing Kerosene.");
    }
    var copy=packageFiles.Select(f=>new{File=f,Relative=Rel(package,f)}).Where(f=>f.Relative.Equals("bin/xinput1_4.dll",StringComparison.OrdinalIgnoreCase)||f.Relative.Equals("mods/ViceHook.dll",StringComparison.OrdinalIgnoreCase)||f.Relative.Equals("mods/Kerosene.asi",StringComparison.OrdinalIgnoreCase)||f.Relative.StartsWith("mods/Kerosene/",StringComparison.OrdinalIgnoreCase)).ToArray();
    for(int i=0;i<copy.Length;i++){Updates.RequireStopped(root);var f=copy[i];string target=Updates.Inside(root,f.Relative);if(File.Exists(target)&&new[]{".ini",".json"}.Contains(Path.GetExtension(target).ToLowerInvariant()))continue;Directory.CreateDirectory(Path.GetDirectoryName(target));touched.Add(f.Relative);File.Copy(f.File,target,true);progress((i+1)*100/copy.Length,"Installing Kerosene: "+f.Relative);}
    if(Updates.Hash(MainFile(root,id))!=Updates.Hash(Path.Combine(package,"mods","Kerosene.asi")))throw new Exception("Kerosene ASI verification failed.");
   }
   if(Updates.Hash(Path.Combine(bin,"larp.exe"))!=engineHash)throw new Exception("Trainer installer unexpectedly changed the Larp EXE.");
   string state=Updates.State(root,"trainer-install-state.xml");var xml=File.Exists(state)?XDocument.Load(state):new XDocument(new XElement("trainers"));foreach(var old in xml.Root.Elements("trainer").Where(e=>(string)e.Attribute("id")==id).ToArray())old.Remove();xml.Root.Add(new XElement("trainer",new XAttribute("id",id),new XAttribute("tag",release.Tag),new XAttribute("hash",Updates.Hash(MainFile(root,id))),new XAttribute("published",release.Published.ToUniversalTime().ToString("o"))));Config.Write(state,xml.ToString());progress(100,"Trainer installed. Restart the game to load it.");
  }catch(Exception ex){
   var errors=new List<string>();var after=id=="menyoo"?Files(bin).Select(f=>Rel(root,f)).ToList():touched;
   foreach(string rel in after.Where(r=>!before.ContainsKey(r))){try{string path=Updates.Inside(root,rel);if(File.Exists(path))File.Delete(path);}catch(Exception e){errors.Add(e.Message);}}
   foreach(var old in before){try{string path=Updates.Inside(root,old.Key);if(!File.Exists(path)||Updates.Hash(path)!=Updates.Hash(old.Value)){Directory.CreateDirectory(Path.GetDirectoryName(path));File.Copy(old.Value,path,true);}}catch(Exception e){errors.Add(e.Message);}}
   throw new Exception("Trainer installation stopped: "+ex.Message+"\n"+(errors.Count==0?"Previous trainer files were restored.":"Some files need manual restoration: "+string.Join("; ",errors))+"\nBackup: "+backup);
  }
  return backup;
 }
}
}
