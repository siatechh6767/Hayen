using System;using System.Linq;using Hayen;
static class CorsairTests{
 public static readonly Device[] Devices=new[]{0x1B5C,0x1B5D,0x1BE3,0x1B4C,0x1B66,0x1BDC}.Select(p=>new SimCorsair{Pid=p}.Device).ToArray();
 static bool Cell(Core c,int level,bool? on){return c.MsPower!=null&&c.MsPower.Percent==level&&c.MsPower.Charging==on;} static bool Bare(Core c){return c.Ms!=null&&c.MsPower==null&&c.Base.DPI==800;}
 public static void Run(Action<string,bool> Ok){
  foreach(int pid in new[]{0x1B5C,0x1B5D}){string n="Corsair "+pid.ToString("x")+": ";var s=new SimCorsair{Pid=pid,Ms=2};var c=MakerTests.Make(s);Ok(n+"read, polling shown only",c.Info.Name==(pid==0x1B5C?"Corsair Nightsword RGB":"Corsair Ironclaw RGB")&&c.Base.DPI==800&&c.Info.Rates.SequenceEqual(new[]{500})&&c.Base.LOD==1&&!c.MsTrusted);
   Ok(n+"request bytes, reading only",s.Log[0]=="0E-01-00-00-00-00-00-00-00-00-00-00"&&s.Log[1]=="0E-13-02-00-00-00-00-00-00-00-00-00"&&s.Log.All(l=>l.StartsWith("0E-")));Ok(n+"no battery",Bare(c));
   MakerTests.Put(c,p=>{p.DPI=3200;p.LOD=2;return p;});Ok(n+"written, exact bytes",!c.Bad&&s.Dpi[2]==3200&&s.Lift==5&&s.Log.Contains("07-13-D2-00-00-80-0C-80-0C-03-0D-17")&&s.Log.Contains("07-13-03-00-05-00-00-00-00-00-00-00"));
   Ok(n+"other stages and colours kept",s.Dpi.SequenceEqual(new[]{400,600,3200,1600,3200,6400})&&s.Colours[2].SequenceEqual(new byte[]{3,13,23}));
   foreach(int v in new[]{100,18000}){int t=v;MakerTests.Put(c,p=>{p.DPI=t;return p;});Ok(n+v+" DPI",!c.Bad&&s.Dpi[2]==v);}
   s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok(n+"ignored change reported",c.Bad&&s.Dpi[2]==18000);}
  var a=new SimCorsair{Stage=0};var k=MakerTests.Make(a);MakerTests.Put(k,p=>{p.DPI=1600;return p;});Ok("Corsair: held sniper stage is not written",k.Bad&&a.Dpi[0]==400&&a.Log.All(l=>l.StartsWith("0E-")));
  a=new SimCorsair{Lift=2};k=MakerTests.Make(a);Ok("Corsair: unnamed lift height is not offered",k.Ms!=null&&k.Info.Lods==null);a=new SimCorsair{Junk=true};k=MakerTests.Make(a);Ok("Corsair: a reply that makes no sense is not shown",k.Ms==null&&k.Items[0].Url!=null);

  a=new SimCorsair{Pid=0x1BE3};k=MakerTests.Make(a);Ok("Corsair Scimitar: read, confirmed model",k.Info.Name=="Corsair Scimitar RGB Elite"&&k.Base.DPI==800&&k.Info.Rates.SequenceEqual(new[]{1000})&&k.Base.LOD==1&&k.MsTrusted&&!k.Info.View);
  Ok("Corsair Scimitar: request bytes, reading only",a.Log.Contains("08-02-21-00-00-00")&&a.Log.All(l=>l.StartsWith("08-02-")));Ok("Corsair Scimitar: no battery, not asked",Bare(k)&&!a.Log.Any(l=>l.StartsWith("08-02-0F")||l.StartsWith("08-02-10")));MakerTests.Put(k,p=>{p.DPI=1600;p.LOD=0;return p;});Ok("Corsair Scimitar: written, exact bytes",!k.Bad&&a.X==1600&&a.Y==1600&&a.Lift==2&&a.Log.Contains("08-01-21-00-40-06")&&a.Log.Contains("08-01-22-00-40-06")&&a.Log.Contains("08-01-06-00-02-00"));
  foreach(int v in new[]{100,18000}){int t=v;MakerTests.Put(k,p=>{p.DPI=t;return p;});Ok("Corsair Scimitar: "+v+" DPI",!k.Bad&&a.X==v&&a.Y==v);}a.Deaf=true;MakerTests.Put(k,p=>{p.DPI=400;return p;});Ok("Corsair Scimitar: ignored change reported",k.Bad&&a.X==18000);
  a=new SimCorsair{Pid=0x1BE3,Mode=2};k=MakerTests.Make(a);Ok("Corsair Scimitar: shown only while iCUE drives it",k.Info.View&&k.Base.DPI==800);a=new SimCorsair{Pid=0x1BE3,Junk=true};k=MakerTests.Make(a);Ok("Corsair Scimitar: a reply that makes no sense is not shown",k.Ms==null&&k.Items[0].Url!=null);
  a=new SimCorsair{Pid=0x1B4C,Rate=3};k=MakerTests.Make(a);Ok("Corsair Ironclaw Wireless: shown only",k.Info.View&&k.Base.DPI==800&&k.Base.Polling==500&&k.Info.Lods==null&&a.Log.All(l=>l.StartsWith("08-02-")));
  a=new SimCorsair{Pid=0x1BDC,Slots=0};k=MakerTests.Make(a);Ok("Corsair receiver: asleep",k.Ms==null&&k.Items[0].Asleep);a.Slots=6;k.Poll().Wait();Ok("Corsair receiver: finds the mouse behind another device",k.Ms!=null&&k.Info.View&&k.Base.DPI==800&&a.Log.Contains("0A-02-21-00-00-00")&&a.Log.All(l=>l.Substring(3,2)=="02"));
  Ok("Corsair receiver: battery, 82.4 percent, request bytes",Cell(k,82,false)&&a.Log.Contains("0A-02-0F-00-00-00")&&a.Log.Contains("0A-02-10-00-00-00"));
  a=new SimCorsair{Pid=0x1B4C,Cell=825,Plug=1};k=MakerTests.Make(a);Ok("Corsair Ironclaw Wireless: battery charging, half rounds up",Cell(k,83,true)&&a.Log.Contains("08-02-0F-00-00-00"));a.Plug=3;a.Cell=1000;Ok("Corsair Ironclaw Wireless: battery full",Cell(MakerTests.Make(a),100,false));a.Plug=0;Ok("Corsair Ironclaw Wireless: battery, unknown state",Cell(MakerTests.Make(a),100,null));a.Cell=1004;Ok("Corsair Ironclaw Wireless: nonsense battery is not shown, the rest is",Bare(MakerTests.Make(a)));
  a=new SimCorsair{Pid=0x1B66,Slots=2};k=MakerTests.Make(a);Ok("Corsair receiver: something else paired is not shown",k.Ms==null&&k.Items[0].Url!=null);
 }
}
