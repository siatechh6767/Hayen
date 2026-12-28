using System;using System.IO;using Microsoft.Win32;using Hayen;
/// Works on a key of its own, never on the list Windows starts programs from.
static class AutoStartTests{
 public static void Run(Action<string,bool> Ok,string dir){
  string root=AutoStart.Root,exe=AutoStart.Exe,own=@"Software\Hayen-test-"+Guid.NewGuid().ToString("N"),off=own+@"\Explorer\StartupApproved\Run";
  try{
   AutoStart.Root=own;string a=Path.Combine(dir,"my app","Hayen.exe"),b=Path.Combine(dir,"moved","Hayen.exe");AutoStart.Exe=a;Func<string> entry=()=>{using(var k=Registry.CurrentUser.OpenSubKey(own+@"\Run"))return k==null?null:k.GetValue("Hayen") as string;};
   Ok("start with Windows: off at first, and looking writes nothing",!AutoStart.On&&Registry.CurrentUser.OpenSubKey(own)==null);AutoStart.Mend();Ok("start with Windows: never switched on by itself",entry()==null);
   Ok("start with Windows: on, quoted and quiet",AutoStart.Set(true)&&AutoStart.On&&entry()=="\""+a+"\" --quiet");
   Action<byte> mark=v=>{using(var k=Registry.CurrentUser.CreateSubKey(off))k.SetValue("Hayen",new byte[]{v,0,0,0,0,0,0,0,0,0,0,0});};
   mark(3);Ok("start with Windows: off in Task Manager is shown as off",!AutoStart.On);Ok("start with Windows: and can be switched on again here",AutoStart.Set(true)&&AutoStart.On);mark(2);Ok("start with Windows: allowed in Task Manager is on",AutoStart.On);
   AutoStart.Exe=b;Ok("start with Windows: another copy does not claim it",!AutoStart.On);Directory.CreateDirectory(Path.GetDirectoryName(a));File.WriteAllText(a,"x");AutoStart.Mend();Ok("start with Windows: a copy that is still there keeps it",entry().Contains("my app"));
   File.Delete(a);mark(3);AutoStart.Mend();Ok("start with Windows: follows a moved program, still off if it was off",entry()=="\""+b+"\" --quiet"&&!AutoStart.On);
   Ok("start with Windows: off removes the entry",AutoStart.Set(false)&&entry()==null&&!AutoStart.On);Ok("start with Windows: off twice is fine",AutoStart.Set(false));
   AutoStart.Pretend=true;Ok("start with Windows: the demo leaves Windows alone",AutoStart.Set(true)&&AutoStart.On&&entry()==null);AutoStart.Set(false);
  }finally{AutoStart.Pretend=false;AutoStart.Root=root;AutoStart.Exe=exe;Registry.CurrentUser.DeleteSubKeyTree(own,false);}
 }}
