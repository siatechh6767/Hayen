using System;using System.Linq;using Hayen;
static class MicrosoftTests{
 public static readonly Device[] Devices={new SimMicrosoft().Device,new SimMicrosoft{Pid=0x0823}.Device};
 public static void Run(Action<string,bool> Ok){
  var s=new SimMicrosoft();var c=MakerTests.Make(s);Ok("Pro IntelliMouse: read",c.Info.Name=="Microsoft Pro IntelliMouse"&&c.Base.DPI==1600&&c.Base.Polling==1000&&c.Base.LOD==0&&c.Info.Lods.Length==2&&c.Info.Rates.SequenceEqual(new[]{125,500,1000})&&!c.MsTrusted);
  Ok("Pro IntelliMouse: only questions on connect",s.Log[0]=="24-97-01-00-00-00-00-00"&&s.Log.All(l=>new[]{"97","84","B6"}.Contains(l.Substring(3,2))));
  s.Log.Clear();MakerTests.Put(c,p=>{p.DPI=3200;p.Polling=125;p.LOD=1;return p;});Ok("Pro IntelliMouse: written",!c.Bad&&s.Dpi==3200&&s.Rate==2&&s.Height==1&&s.Log.Contains("24-96-02-80-0C-00-00-00")&&s.Log.Contains("24-83-01-02-00-00-00-00")&&s.Log.Contains("24-B8-01-01-00-00-00-00")&&!s.Log.Any(l=>l.Substring(3,2)=="B2"));
  foreach(int v in new[]{200,16000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Pro IntelliMouse: "+v+" DPI",!c.Bad&&s.Dpi==v&&c.Base.DPI==v);}
  s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=800;return p;});Ok("Pro IntelliMouse: ignored change reported",c.Bad&&c.Base.DPI==16000);
  s=new SimMicrosoft{Height=3};c=MakerTests.Make(s);Ok("Pro IntelliMouse: measured height is not offered",c.Ms!=null&&c.Info.Lods==null);MakerTests.Put(c,p=>{p.DPI=800;return p;});Ok("Pro IntelliMouse: measured height kept",!c.Bad&&s.Height==3&&s.Dpi==800);
  s=new SimMicrosoft{Rate=9};Ok("Pro IntelliMouse: nonsense not shown",MakerTests.Make(s).Ms==null);s=new SimMicrosoft{Dpi=0};Ok("Pro IntelliMouse: 0 DPI not shown",MakerTests.Make(s).Ms==null);s=new SimMicrosoft{On=false};Ok("Pro IntelliMouse: no answer",MakerTests.Make(s).Ms==null);
  s=new SimMicrosoft{Pid=0x0823};c=MakerTests.Make(s);Ok("Classic IntelliMouse: read, no polling rate claimed",c.Info.Name=="Microsoft Classic IntelliMouse"&&c.Base.DPI==1600&&c.Info.Rates.Length==0&&c.Info.Lods==null&&c.Info.Max==3200&&s.Log.All(l=>l=="24-97-01-00-00-00-00-00"));
  foreach(int v in new[]{400,3200}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Classic IntelliMouse: "+v+" DPI",!c.Bad&&s.Dpi==v&&c.Base.DPI==v);}Ok("Classic IntelliMouse: bytes",s.Log.Contains("24-96-03-00-80-0C-00-00")&&s.Log.All(l=>l.Substring(3,2)=="96"||l.Substring(3,2)=="97"));
  s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=800;return p;});Ok("Classic IntelliMouse: ignored change reported",c.Bad&&c.Base.DPI==3200);
 }
}
