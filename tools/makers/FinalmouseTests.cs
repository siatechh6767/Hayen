using System;using System.Linq;using Hayen;
static class FinalmouseTests{
 public static readonly Device[] Devices={new SimFinalmouse().Device};
 public static void Run(Action<string,bool> Ok){int pace=MouseSession.Pace;MouseSession.Pace=0;try{
  var s=new SimFinalmouse();var c=MakerTests.Make(s);Ok("Finalmouse UltralightX: read",c.Info.Name=="Finalmouse UltralightX"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==0&&c.Info.Toggles.Length==0&&!c.MsTrusted);
  Ok("Finalmouse UltralightX: request bytes, questions only",s.Log.Distinct().SequenceEqual(new[]{"04-02-95-00-00-00-00-00","04-02-E0-00-00-00-00-00"}));
  s.Log.Clear();MakerTests.Put(c,p=>{p.DPI=1600;return p;});Ok("Finalmouse UltralightX: DPI written, nothing else sent",!c.Bad&&s.Dpi==1600&&s.Rate==1000&&s.Lod==1&&s.Log.Where(l=>l[4]!='2').SequenceEqual(new[]{"04-04-90-02-40-06-00-00"}));
  MakerTests.Put(c,p=>{p.Polling=8000;p.LOD=1;return p;});Ok("Finalmouse UltralightX: polling and lift-off written",!c.Bad&&s.Dpi==1600&&s.Rate==8000&&s.Lod==2&&s.Log.Contains("04-04-91-02-40-1F-00-00")&&s.Log.Contains("04-03-95-01-02-00-00-00"));
  foreach(int v in new[]{50,26000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Finalmouse UltralightX: "+v+" DPI",!c.Bad&&s.Dpi==v);}
  s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Finalmouse UltralightX: ignored change reported",c.Bad&&c.Base.DPI==26000);
  s=new SimFinalmouse{On=false};c=MakerTests.Make(s);Ok("Finalmouse UltralightX: asleep",c.Ms==null&&c.Items[0].Asleep);s.On=true;c.Poll().Wait();Ok("Finalmouse UltralightX: wakes",c.Base.DPI==800);
  s=new SimFinalmouse{NoHeight=true};c=MakerTests.Make(s);Ok("Finalmouse UltralightX: lift-off not offered when not reported",c.Ms!=null&&c.Info.Lods==null);s.Dpi=0;c=MakerTests.Make(s);Ok("Finalmouse UltralightX: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);
  // 3.856 V lies 116/140 of the way from 3.74 (25 %) to 3.88 (50 %): 45.7
  s=new SimFinalmouse();c=MakerTests.Make(s);Ok("Finalmouse battery: by voltage, nothing more asked",c.MsPower!=null&&c.MsPower.Percent==46&&c.MsPower.Charging==null&&s.Log.Distinct().Count()==2);
  foreach(var t in new[]{new{V=4170,P=75},new{V=4380,P=100},new{V=3660,P=10}}){s.Volt=t.V;c=MakerTests.Make(s);Ok("Finalmouse battery: "+t.V+" mV",c.MsPower!=null&&c.MsPower.Percent==t.P);}
  s.Soc=82;s.Plug=1;c=MakerTests.Make(s);Ok("Finalmouse battery: own percentage first, charging",c.MsPower!=null&&c.MsPower.Percent==82&&c.MsPower.Charging==true);s.Plug=0;c=MakerTests.Make(s);Ok("Finalmouse battery: not charging",c.MsPower!=null&&c.MsPower.Charging==false);
  s.Soc=101;c=MakerTests.Make(s);Ok("Finalmouse battery: nonsense percentage not shown, DPI is",c.MsPower==null&&c.Base.DPI==800);s.Soc=-1;foreach(int v in new[]{0,2900,9000}){s.Volt=v;c=MakerTests.Make(s);Ok("Finalmouse battery: "+v+" mV not shown, DPI is",c.MsPower==null&&c.Base.DPI==800);}
 }finally{MouseSession.Pace=pace;}}
}
