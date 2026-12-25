using System;using System.IO;using System.Linq;using System.Reflection;using System.Security.Cryptography;using Hayen;
static class UpdateTests{
 public static void Run(Action<string,bool> Ok,string dir){
  var now=new Version(0,23,0);Func<string,string> tag=t=>"{\"tag_name\":\""+t+"\",\"assets\":[]}";Func<string,Version> look=t=>{var u=Update.Parse(tag(t),now);return u==null?null:u.Version;};Func<Action,bool> bad=a=>{try{a();return false;}catch{return true;}};
  Ok("update: newer release found",look("v1.2")==new Version(1,2,0)&&look("0.23.1")==new Version(0,23,1));Ok("update: 0.100 is newer than 0.23",look("v0.100")!=null);
  Ok("update: same or older is no update",new[]{"v0.23","0.23.0","v0.22.1","v0.9"}.All(t=>look(t)==null));Ok("update: unreadable answers reported",new[]{"{}","[]","{\"tag_name\":\"new\"}"}.All(t=>bad(()=>Update.Parse(t,now))));
  Ok("update: version names",Update.Name(now)=="0.23"&&Update.Name(new Version(0,23,1))=="0.23.1");
  string own="https://github.com/"+Update.Repo+"/releases/download/v1.2/Hayen.exe",hash="sha256:"+new string('a',64);
  Func<string,string,string,Update> with=(n,url,h)=>Update.Parse("{\"tag_name\":\"v1.2\",\"assets\":[{\"name\":\""+n+"\",\"browser_download_url\":\""+url+"\","+(h==null?"\"digest\":null":"\"digest\":\""+h+"\"")+"}]}",now);
  Ok("update: file of the release found",with("Hayen.exe",own,hash).Url==own);
  Ok("update: other files, places and missing checksums are not installed",with("Other.exe",own,hash).Url==null&&with("Hayen.exe","https://example.com/Hayen.exe",hash).Url==null&&with("Hayen.exe",own.Replace("https","http"),hash).Url==null&&with("Hayen.exe",own.Replace(Update.Repo,"someone/Hayen"),hash).Url==null&&with("Hayen.exe",own,null).Url==null&&with("Hayen.exe",own,"sha256:12").Url==null);
  // a stand-in program made on the spot, never started
  string d=Path.Combine(dir,"upd");Directory.CreateDirectory(d);string exe=Path.Combine(d,"My Hayen.exe");Func<string,string,byte[]> make=(name,ver)=>{var a=AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName(name){Version=new Version(ver)},System.Reflection.Emit.AssemblyBuilderAccess.Save,d);a.DefineDynamicModule("m","made.exe");a.Save("made.exe");var b=File.ReadAllBytes(Path.Combine(d,"made.exe"));File.Delete(Path.Combine(d,"made.exe"));return b;};
  Func<byte[],string,Update> rel=(b,v)=>{using(var h=SHA256.Create())return new Update{Version=new Version(v),Url=own,Hash=BitConverter.ToString(h.ComputeHash(b)).Replace("-","").ToLower()};};
  var good=make("Hayen","1.2.0.0");File.WriteAllText(exe,"present");Func<bool> same=()=>File.ReadAllText(exe)=="present"&&Directory.GetFiles(d).Length==1;
  var broken=(byte[])good.Clone();broken[good.Length-1]^=1;Ok("update: a damaged file changes nothing",bad(()=>rel(good,"1.2.0").Place(exe,broken))&&same());Ok("update: another version than announced changes nothing",bad(()=>rel(good,"1.3.0").Place(exe,good))&&same());
  var alien=make("Other","1.2.0.0");Ok("update: another program changes nothing",bad(()=>rel(alien,"1.2.0").Place(exe,alien))&&same());
  using(File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.None))Ok("update: a locked program is left alone",bad(()=>rel(good,"1.2.0").Place(exe,good)));Ok("update: and nothing is left lying around",same());
  rel(good,"1.2.0").Place(exe,good);Ok("update: new one in place under the owner's file name, old one kept",File.ReadAllBytes(exe).SequenceEqual(good)&&File.ReadAllText(Path.Combine(d,"My Hayen.old.exe"))=="present");Update.Tidy(exe);Ok("update: old one removed at the next start",Directory.GetFiles(d).Length==1);
 }}
