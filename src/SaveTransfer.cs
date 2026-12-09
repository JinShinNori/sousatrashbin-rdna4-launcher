using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace LarpDashboard {
public sealed class SaveArchiveInfo {public string Title,Hash;public int Files;}
public static class SaveTransfer {
 const string Manifest="sousa-save-export.xml";const long Limit=2L*1024*1024*1024;
 static void Walk(string directory,List<string> files,List<string> folders){
  if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)throw new Exception("Linked save folders are not supported.");
  foreach(string file in Directory.GetFiles(directory)){if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new Exception("Linked save files are not supported.");files.Add(file);if(files.Count>20000)throw new Exception("Too many files in save storage.");}
  foreach(string folder in Directory.GetDirectories(directory)){folders.Add(folder);Walk(folder,files,folders);}
 }
 static string Relative(string root,string file){return file.Substring(root.TrimEnd(Path.DirectorySeparatorChar).Length+1).Replace('\\','/');}
 static string ValidateStorage(string root,string storage){
  string path=Path.GetFullPath(storage).TrimEnd(Path.DirectorySeparatorChar);string installation=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
  if(!Updates.SaveFolders(root).Any(p=>string.Equals(Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar),path,StringComparison.OrdinalIgnoreCase)))throw new Exception("Select a save storage found by this launcher's locator.");
  Updates.Inside(installation,Relative(installation,path));return path;
 }
 static string CopyHash(Stream input,Stream output,long expected){
  using(var sha=SHA256.Create()){byte[] buffer=new byte[65536];int read;long count=0;while((read=input.Read(buffer,0,buffer.Length))>0){count+=read;if(count>expected||count>Limit)throw new Exception("Save file exceeds its declared size.");output.Write(buffer,0,read);sha.TransformBlock(buffer,0,read,null,0);}sha.TransformFinalBlock(new byte[0],0,0);if(count!=expected)throw new Exception("Save file size mismatch.");return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();}
 }
 public static void Export(string root,string storage,string destination){
  Updates.RequireStopped(root);storage=ValidateStorage(root,storage);destination=Path.GetFullPath(destination);
  if(destination.StartsWith(storage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Save the export ZIP outside the game's save storage.");
  var files=new List<string>();var folders=new List<string>();Walk(storage,files,folders);if(files.Sum(f=>new FileInfo(f).Length)>Limit)throw new Exception("Save storage exceeds the 2 GB export limit.");
  var manifest=new XElement("save-export",new XAttribute("format","1"),new XAttribute("title",new DirectoryInfo(storage).Parent.Name),new XAttribute("exported",DateTime.UtcNow.ToString("o")));
  string temporary=destination+".partial-"+Guid.NewGuid().ToString("N");
  try{
   using(var zip=ZipFile.Open(temporary,ZipArchiveMode.Create)){
    foreach(string folder in folders)manifest.Add(new XElement("directory",new XAttribute("path",Relative(storage,folder))));
    foreach(string file in files){Updates.RequireStopped(root);string relative=Relative(storage,file);long length=new FileInfo(file).Length;string hash;using(var input=File.OpenRead(file))using(var output=zip.CreateEntry("storage/"+relative,CompressionLevel.Optimal).Open())hash=CopyHash(input,output,length);manifest.Add(new XElement("file",new XAttribute("path",relative),new XAttribute("size",length),new XAttribute("sha256",hash)));}
    using(var writer=new StreamWriter(zip.CreateEntry(Manifest).Open(),new UTF8Encoding(false)))writer.Write(manifest.ToString());
   }
   if(File.Exists(destination))File.Replace(temporary,destination,null);else File.Move(temporary,destination);
  }catch{if(File.Exists(temporary))File.Delete(temporary);throw;}
 }
 static XElement ReadManifest(ZipArchive zip){
  var entries=zip.Entries.Where(e=>e.FullName==Manifest).ToArray();if(entries.Length!=1||entries[0].Length>16*1024*1024)throw new Exception("Choose a ZIP exported by this launcher (missing or invalid save manifest).");
  using(var stream=entries[0].Open())using(var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16*1024*1024})){
   var root=XDocument.Load(reader).Root;if(root.Name!="save-export"||(string)root.Attribute("format")!="1")throw new Exception("Unsupported save archive format.");return root;
  }
 }
 // True if this ZIP is this launcher's own save-export format (has the manifest ReadManifest expects).
 // Used to tell apart "Export saves to ZIP" round-trips (storage/, this launcher only) from a save
 // ZIP made by any other Larp-descended launcher (saves/, no manifest) in the single Import button.
 public static bool IsOwnExport(string archive){
  try{using(var zip=ZipFile.OpenRead(archive)){ReadManifest(zip);return true;}}catch{return false;}
 }
 public static SaveArchiveInfo Inspect(string archive){using(var zip=ZipFile.OpenRead(archive)){var m=ReadManifest(zip);string title=(string)m.Attribute("title");if(!System.Text.RegularExpressions.Regex.IsMatch(title??"",@"^[0-9A-Fa-f]{8}$"))throw new Exception("Invalid save title identifier.");if(m.Elements("file").Count()>20000)throw new Exception("Too many save files.");return new SaveArchiveInfo{Title=title,Files=m.Elements("file").Count(),Hash=Updates.Hash(archive)};}}
 public static string Import(string root,string storage,string archive,SaveArchiveInfo approved){
  Updates.RequireStopped(root);storage=ValidateStorage(root,storage);if(Updates.Hash(archive)!=approved.Hash)throw new Exception("The ZIP changed after inspection. Select it again.");
  string title=new DirectoryInfo(storage).Parent.Name;if(!string.Equals(title,approved.Title,StringComparison.OrdinalIgnoreCase))throw new Exception("This ZIP belongs to another game title. Saves are not converted.");
  string stage=Updates.Inside(root,"launcher-downloads/save-import-"+Guid.NewGuid().ToString("N"));string payload=Path.Combine(stage,"storage");Directory.CreateDirectory(payload);
  using(var zip=ZipFile.OpenRead(archive)){
   var manifest=ReadManifest(zip);var expected=new Dictionary<string,XElement>(StringComparer.OrdinalIgnoreCase);
   foreach(var file in manifest.Elements("file")){string relative=(string)file.Attribute("path");Updates.Inside(payload,relative);if(expected.ContainsKey(relative))throw new Exception("Duplicate save path in manifest.");expected.Add(relative,file);}
   foreach(var folder in manifest.Elements("directory")){string path=Updates.Inside(payload,(string)folder.Attribute("path"));Directory.CreateDirectory(path);}
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
   foreach(var entry in zip.Entries){
    if(entry.FullName==Manifest)continue;if(!entry.FullName.StartsWith("storage/",StringComparison.Ordinal))throw new Exception("Unexpected file outside save storage.");
    if(((entry.ExternalAttributes>>16)&0xF000)==0xA000||(entry.ExternalAttributes&0x400)!=0)throw new Exception("Archive links are unsupported.");
    string relative=entry.FullName.Substring(8);string path=Updates.Inside(payload,relative);if(!expected.ContainsKey(relative)||!seen.Add(relative))throw new Exception("Unexpected or duplicate save file.");
    var item=expected[relative];long length;if(!long.TryParse((string)item.Attribute("size"),out length)||length<0||length!=entry.Length||(total+=length)>Limit)throw new Exception("Invalid save file size.");
    string expectedHash=(string)item.Attribute("sha256");if(!System.Text.RegularExpressions.Regex.IsMatch(expectedHash??"",@"^[a-fA-F0-9]{64}$"))throw new Exception("Invalid save checksum.");
    Directory.CreateDirectory(Path.GetDirectoryName(path));string hash;using(var input=entry.Open())using(var output=File.Create(path))hash=CopyHash(input,output,length);if(!string.Equals(hash,expectedHash,StringComparison.OrdinalIgnoreCase))throw new Exception("Save file checksum mismatch.");
   }
   if(seen.Count!=expected.Count)throw new Exception("Save archive is incomplete.");
  }
  var oldFiles=new List<string>();var oldFolders=new List<string>();Walk(storage,oldFiles,oldFolders);Updates.RequireStopped(root);
  string backup=Updates.Inside(root,Updates.Home+"/Backups/save-before-import-"+title+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));Directory.CreateDirectory(backup);string previous=Updates.Inside(backup,"storage");
  // Both absolute move paths were verified inside the selected installation; links were rejected.
  Directory.Move(storage,previous);
  try{Updates.RequireStopped(root);Directory.Move(payload,storage);}catch(Exception ex){string location=previous;try{if(!Directory.Exists(storage)){Directory.Move(previous,storage);location=storage;}}catch(Exception restore){throw new Exception("Import failed: "+ex.Message+"\nRestore could not finish: "+restore.Message+"\nBackup is preserved at "+previous);}throw new Exception("Import failed: "+ex.Message+"\nPrevious saves are preserved at "+location);}
  return previous;
 }
 // The newer save layout (data/<title>/saves/<ownerId>/<guid>/<Container>~<hash>/v<N>) is shared across
 // every Larp-descended build (Bogdy, dilih, this launcher's own), so a folder from one of those other
 // launchers can be dropped straight in without this launcher's own export/manifest format.
 public static List<string> ContainerSaveFolders(string root){
  var found=new List<string>();string data=Path.Combine(root,"data");if(!Directory.Exists(data))return found;
  foreach(string title in Directory.GetDirectories(data)){
   if((File.GetAttributes(title)&FileAttributes.ReparsePoint)!=0)continue;string saves=Path.Combine(title,"saves");
   if(!Directory.Exists(saves)||(File.GetAttributes(saves)&FileAttributes.ReparsePoint)!=0)continue;
   foreach(string owner in Directory.GetDirectories(saves)){
    if((File.GetAttributes(owner)&FileAttributes.ReparsePoint)!=0)continue;
    foreach(string guid in Directory.GetDirectories(owner)){if((File.GetAttributes(guid)&FileAttributes.ReparsePoint)==0)found.Add(guid);}
   }
  }
  return found.OrderBy(s=>s).ToList();
 }
 static bool LooksLikeSaveFolder(string folder){
  return Directory.GetDirectories(folder).Select(Path.GetFileName).Any(n=>
   n.StartsWith("Player~",StringComparison.OrdinalIgnoreCase)||n.StartsWith("SARC",StringComparison.OrdinalIgnoreCase)||n.StartsWith("SettingsProfileSettings~",StringComparison.OrdinalIgnoreCase));
 }
 static void CopyTree(string source,string dest){
  if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)throw new Exception("Linked save folders are not supported: "+source);
  Directory.CreateDirectory(dest);
  foreach(string dir in Directory.GetDirectories(source))CopyTree(dir,Path.Combine(dest,Path.GetFileName(dir)));
  foreach(string file in Directory.GetFiles(source)){
   if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new Exception("Linked save files are not supported: "+file);
   File.Copy(file,Path.Combine(dest,Path.GetFileName(file)),true);
  }
 }
 static string ReplaceContainer(string root,string container,string source){
  Updates.RequireStopped(root);
  string path=Path.GetFullPath(container).TrimEnd(Path.DirectorySeparatorChar);
  if(!ContainerSaveFolders(root).Any(p=>string.Equals(Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar),path,StringComparison.OrdinalIgnoreCase)))throw new Exception("Select a save folder found by this launcher's locator.");
  if(string.Equals(source.TrimEnd(Path.DirectorySeparatorChar),path,StringComparison.OrdinalIgnoreCase))throw new Exception("Source and destination are the same folder.");
  if(!LooksLikeSaveFolder(source))throw new Exception("This doesn't look like a compatible save folder (expected Player~ / SARC#### ~ / SettingsProfileSettings~ subfolders).");
  string backup=Updates.Inside(root,Updates.Home+"/Backups/save-before-import-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));Directory.CreateDirectory(backup);string previous=Updates.Inside(backup,"saves");
  Directory.Move(path,previous);
  try{Updates.RequireStopped(root);CopyTree(source,path);}catch(Exception ex){string location=previous;try{if(!Directory.Exists(path)){Directory.Move(previous,path);location=path;}}catch(Exception restore){throw new Exception("Import failed: "+ex.Message+"\nRestore could not finish: "+restore.Message+"\nBackup is preserved at "+previous);}throw new Exception("Import failed: "+ex.Message+"\nPrevious saves are preserved at "+location);}
  return previous;
 }
 // Imports a plain save folder (no ZIP, no manifest) copied over from another Larp-descended launcher
 // (Bogdy, dilih, etc.). Backs the current save container up first, same as Import() above. Searches
 // recursively, same as the ZIP import below, so picking an outer folder (the title folder, "saves",
 // or its <guid> subfolder — easy to do by mistake in a folder-tree picker) still finds the right spot.
 public static string ImportFolder(string root,string container,string sourceFolder){
  string picked=Path.GetFullPath(sourceFolder).TrimEnd(Path.DirectorySeparatorChar);
  if(!Directory.Exists(picked))throw new Exception("Source save folder not found.");
  if((File.GetAttributes(picked)&FileAttributes.ReparsePoint)!=0)throw new Exception("Linked save folders are not supported.");
  string source=FindSaveRoot(picked);
  return ReplaceContainer(root,container,source);
 }
 static string FindSaveRoot(string stage){
  var queue=new Queue<string>();queue.Enqueue(stage);
  while(queue.Count>0){
   string dir=queue.Dequeue();if(LooksLikeSaveFolder(dir))return dir;
   foreach(string sub in Directory.GetDirectories(dir)){if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)!=0)continue;queue.Enqueue(sub);}
  }
  throw new Exception("This doesn't look like a compatible save backup (expected Player~ / SARC####~ / SettingsProfileSettings~ somewhere inside it).");
 }
 // Imports a plain ZIP (no manifest required) made by any other launcher's own "export saves" feature,
 // or just a ZIP of that launcher's save folder made by hand. Looks for the save containers at the top
 // of the ZIP or one folder in, since most launchers wrap the folder they zipped.
 public static string ImportArchiveFolder(string root,string container,string archive){
  string stage=Updates.Inside(root,"launcher-downloads/save-import-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
  try{
   using(var zip=ZipFile.OpenRead(archive)){
    long total=0;
    foreach(var entry in zip.Entries){
     string full=entry.FullName.Replace('\\','/').TrimEnd('/');if(full.Length==0)continue;
     string path=Updates.Inside(stage,full);
     if(entry.FullName.EndsWith("/")||entry.Name.Length==0){Directory.CreateDirectory(path);continue;}
     if(((entry.ExternalAttributes>>16)&0xF000)==0xA000||(entry.ExternalAttributes&0x400)!=0)throw new Exception("Archive links are unsupported.");
     Directory.CreateDirectory(Path.GetDirectoryName(path));total+=entry.Length;if(entry.Length>512L*1024*1024||total>Limit)throw new Exception("This ZIP is too large to be a save backup.");
     using(var input=entry.Open())using(var output=File.Create(path))input.CopyTo(output);
    }
   }
   string source=FindSaveRoot(stage);
   return ReplaceContainer(root,container,source);
  }finally{try{if(Directory.Exists(stage))Directory.Delete(stage,true);}catch{}}
 }
}
}
