using System;
using System.IO;
using System.Runtime.InteropServices;

namespace LarpDashboard {
// The classic System.Windows.Forms.FolderBrowserDialog (used elsewhere in this project) is the old
// tree-only browser with no address bar and no way to paste a path. This wraps the modern Windows
// folder picker (the same one File Explorer's own "Open folder" uses) via its native COM interface,
// so people can type/paste a path or use the sidebar instead of hunting through a tree.
static class NativeFolderPicker {
 [ComImport,Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] class FileOpenDialogRCW{}
 [ComImport,Guid("d57c7288-d4ad-4768-be02-9d969532d960"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IFileOpenDialog {
  [PreserveSig]int Show(IntPtr parent);
  void SetFileTypes(uint cFileTypes,IntPtr rgFilterSpec);void SetFileTypeIndex(uint iFileType);void GetFileTypeIndex(out uint piFileType);
  void Advise(IntPtr pfde,out uint pdwCookie);void Unadvise(uint dwCookie);
  void SetOptions(uint fos);void GetOptions(out uint fos);
  void SetDefaultFolder(IShellItem psi);void SetFolder(IShellItem psi);void GetFolder(out IShellItem ppsi);void GetCurrentSelection(out IShellItem ppsi);
  void SetFileName(string pszName);void GetFileName(out IntPtr pszName);void SetTitle(string pszTitle);void SetOkButtonLabel(string pszText);void SetFileNameLabel(string pszLabel);
  void GetResult(out IShellItem ppsi);void AddPlace(IShellItem psi,uint fdap);void SetDefaultExtension(string pszDefaultExtension);void Close(int hr);
  void SetClientGuid(ref Guid guid);void ClearClientData();void SetFilter(IntPtr pFilter);
  void GetResults(out IntPtr ppenum);void GetSelectedItems(out IntPtr ppsai);
 }
 [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellItem {
  void BindToHandler(IntPtr pbc,ref Guid bhid,ref Guid riid,out IntPtr ppv);void GetParent(out IShellItem ppsi);
  void GetDisplayName(uint sigdnName,out IntPtr ppszName);void GetAttributes(uint sfgaoMask,out uint psfgaoAttribs);void Compare(IShellItem psi,uint hint,out int piOrder);
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
 static extern void SHCreateItemFromParsingName(string pszPath,IntPtr pbc,ref Guid riid,[MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);
 const uint FOS_PICKFOLDERS=0x20,FOS_FORCEFILESYSTEM=0x40,FOS_PATHMUSTEXIST=0x800;
 const uint SIGDN_FILESYSPATH=0x80058000;
 const int ERROR_CANCELLED=unchecked((int)0x800704C7);
 static readonly Guid ShellItemIid=typeof(IShellItem).GUID;
 // Returns the picked path, or null if the user cancelled or the native dialog could not be created
 // (very old/locked-down Windows) — callers should fall back to FolderBrowserDialog on null+exception.
 public static string Pick(IntPtr owner,string title,string initialDirectory=null){
  var dialog=(IFileOpenDialog)new FileOpenDialogRCW();
  try{
   dialog.SetOptions(FOS_PICKFOLDERS|FOS_FORCEFILESYSTEM|FOS_PATHMUSTEXIST);
   if(!string.IsNullOrEmpty(title))dialog.SetTitle(title);
   if(!string.IsNullOrEmpty(initialDirectory)&&Directory.Exists(initialDirectory)){
    try{IShellItem folder;Guid iid=ShellItemIid;SHCreateItemFromParsingName(initialDirectory,IntPtr.Zero,ref iid,out folder);if(folder!=null)dialog.SetFolder(folder);}catch{}
   }
   int hr=dialog.Show(owner);
   if(hr==ERROR_CANCELLED||hr!=0)return null;
   IShellItem item;dialog.GetResult(out item);
   IntPtr ptr;item.GetDisplayName(SIGDN_FILESYSPATH,out ptr);
   try{return Marshal.PtrToStringUni(ptr);}finally{Marshal.FreeCoTaskMem(ptr);}
  }finally{Marshal.ReleaseComObject(dialog);}
 }
}
}
