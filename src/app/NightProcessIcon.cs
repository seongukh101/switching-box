using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
public static class SbProcImageIcon {
 [DllImport("kernel32.dll", SetLastError=true)]
 static extern IntPtr OpenProcess(uint access, bool inherit, int id);
 [DllImport("kernel32.dll", SetLastError=true)]
 static extern bool CloseHandle(IntPtr handle);
 [DllImport("kernel32.dll", SetLastError=true)]
 static extern bool GetProcessTimes(IntPtr handle, out long created, out long exited, out long kernel, out long user);
 [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
 static extern bool QueryFullProcessImageName(IntPtr handle, uint flags, StringBuilder file, ref int size);
 [DllImport("shell32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
 static extern uint ExtractIconExW(string file, int index, IntPtr[] large, IntPtr[] small, uint count);
 [DllImport("user32.dll", SetLastError=true)]
 static extern bool DestroyIcon(IntPtr icon);
 static readonly Dictionary<string,string> cache=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static readonly Queue<string> order=new Queue<string>();
 static string ReadPath(int id,long birth){
  IntPtr h=OpenProcess(0x1000,false,id);
  if(h==IntPtr.Zero)return null;
  try{
   long c,x,k,u;
   if(!GetProcessTimes(h,out c,out x,out k,out u) || DateTime.FromFileTimeUtc(c).Ticks!=birth)return null;
   var path=new StringBuilder(32768);int size=path.Capacity;
   return QueryFullProcessImageName(h,0,path,ref size)? path.ToString():null;
  }finally{CloseHandle(h);}
 }
 static bool IsLocalOrdinaryExecutable(string path){
  if(String.IsNullOrEmpty(path)||path.Length<7||!Char.IsLetter(path[0])||path[1]!=':'||path[2]!='\\'||
     path.IndexOf(':',2)>=0||!Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase))return false;
  var root=Path.GetPathRoot(path);
  if(!String.Equals(Path.GetFullPath(path),path,StringComparison.OrdinalIgnoreCase)||new DriveInfo(root).DriveType!=DriveType.Fixed)return false;
  string seen=root;
  foreach(string part in path.Substring(root.Length).Split('\\')){
   seen=Path.Combine(seen,part);
   if((File.GetAttributes(seen)&FileAttributes.ReparsePoint)!=0)return false;
  }
  return new FileInfo(path).Length<=512L*1024*1024;
 }
 public static string Read(int id,long birth){
  try{
   var path=ReadPath(id,birth);
   if(!IsLocalOrdinaryExecutable(path))return null;
   string key=path+"|"+File.GetLastWriteTimeUtc(path).Ticks;
   string found;
   if(cache.TryGetValue(key,out found))return found;
   var icons=new IntPtr[1];
   string png=null;
   try {
    if(ExtractIconExW(path,0,null,icons,1)==1&&icons[0]!=IntPtr.Zero) {
     using(var copy=(Icon)Icon.FromHandle(icons[0]).Clone())
     using(var src=copy.ToBitmap())
     using(var bmp=new Bitmap(src,18,18))
     using(var mem=new MemoryStream()){
      bmp.Save(mem,ImageFormat.Png);
      if(mem.Length<=5000)png=Convert.ToBase64String(mem.ToArray());
     }
    }
   }finally{if(icons[0]!=IntPtr.Zero)DestroyIcon(icons[0]);}
   if(cache.Count>=256)cache.Remove(order.Dequeue());
   cache[key]=png;order.Enqueue(key);
   return png;
  }catch{return null;}
 }
}