// Logitech settings only some mice have: adjustable click depth, angle snapping, switch mode. Simulated devices only.
using System;using System.IO;using System.Linq;using System.Threading.Tasks;using Hayen;
static class LogiExtraTests{
 static readonly string[] Click={"act","rt","rapid","rel","hap"};
 public static void Run(Action<string,bool> Ok,string root){
  int n=0;Func<SimLogi.State,Core> make=x=>{var k=new Core(new SimBus{Keyboard=false,Mouse=false,Logi=x},Path.Combine(root,"logix"+n++));k.Catalog.Online=()=>false;k.Ask=(h,t,o)=>Task.FromResult(true);k.Scan().Wait();return k;};
  Action<Core,Func<MouseProfile,MouseProfile>> put=(k,f)=>{k.Edit(f(k.Draft));k.ApplyMouse().Wait();};Func<Core,string> keys=k=>string.Join(",",k.Info.Extras.Select(e=>e.Key));
  foreach(bool ext in new[]{true,false}){var p0=new SimLogi.State{Extended=ext};var k0=make(p0);string g=ext?"extended: ":"classic: ";Ok("Logitech "+g+"no extra settings, no click depth",k0.IsLogi&&k0.Info.Extras.Length==0&&k0.Base.More==null&&k0.Info.Kind=="logi PRO X SUPERLIGHT 2"&&!k0.Info.Extras.Any(e=>Click.Any(e.Key.StartsWith)));
   put(k0,p=>{p.DPI=1600;p.Polling=500;if(ext)p.LOD=2;return p;});Ok("Logitech "+g+"changed as before",!k0.Bad&&!k0.Dirty&&p0.Mode==2&&p0.Dpi==1600&&p0.Rate==500&&(!ext||p0.Lod==2));k0.UseOnboard().Wait();Ok("Logitech "+g+"back to the profile",p0.Mode==1&&k0.Base.DPI==800);}

  // features: 5 profiles, 7 buttons; bytes of a button: depth 5, rapid trigger 2 off, haptics 3, each in the upper six bits
  Func<SimLogi.State> strike=()=>new SimLogi.State{Name="PRO X2 SUPERSTRIKE",Hits=true,Status=0,Memory=8,Lod=2};var s=strike();var c=make(s);
  Ok("Superstrike: read, limits from the mouse",c.Info.Name=="Logitech PRO X2 SUPERSTRIKE"&&keys(c)=="actL,actR,rapidL,rapidR,rtL,rtR,hapL,hapR"&&c.Base.Ask("actL",0)==5&&c.Base.Ask("rapidL",9)==0&&c.Base.Ask("rtL",0)==2&&c.Base.Ask("hapL",9)==3&&c.Base.Ask("rapidR",9)==1&&c.Info.Extras[0].Values.SequenceEqual(Extra.Range(1,10))&&c.Info.Extras[4].Values.SequenceEqual(Extra.Range(1,5))&&c.Info.Extras[6].Values.SequenceEqual(Extra.Range(0,5)));
  Ok("Superstrike: connecting only reads",s.Mode==1&&s.Log.Contains("01-07-0A-00-00-00-00-00-00")&&s.Log.Contains("01-07-2A-01-00-00-00-00-00")&&!s.Log.Any(l=>l.StartsWith("01-07-1")||l.StartsWith("01-05-1")||l.StartsWith("01-09-1")||l.StartsWith("01-07-3")));Ok("Superstrike: no optical switches to choose",!keys(c).Contains("switch"));
  s.Log.Clear();put(c,p=>p.With("actL",8));Ok("Superstrike: depth, exact bytes, other values kept",!c.Bad&&!c.Dirty&&s.Log.Where(l=>l.StartsWith("01-07-1")).SequenceEqual(new[]{"01-07-1A-00-20-08-0C-00-00"})&&s.Mode==2&&s.Tune[1].SequenceEqual(new byte[]{0x16,0x0B,0x0D}));
  put(c,p=>p.With("rapidL",1));Ok("Superstrike: rapid trigger on, its level kept",!c.Bad&&s.Tune[0].SequenceEqual(new byte[]{0x20,0x09,0x0C}));put(c,p=>p.With("rtL",5));Ok("Superstrike: level changed, still on",!c.Bad&&s.Tune[0].SequenceEqual(new byte[]{0x20,0x15,0x0C}));
  put(c,p=>{p.DPI=1600;return p.With("actR",1).With("rapidR",0).With("rtR",4).With("hapR",0).With("hapL",5).With("actL",10);});Ok("Superstrike: many at once with DPI, unknown bits kept",!c.Bad&&s.Dpi==1600&&s.Tune[0].SequenceEqual(new byte[]{0x28,0x15,0x14})&&s.Tune[1].SequenceEqual(new byte[]{0x06,0x12,0x01}));
  Ok("Superstrike: profile memory never written",!s.Log.Any(l=>new[]{"5","6","7","8"}.Any(f=>l.StartsWith("01-05-"+f))));string kind=c.Info.Kind;c.ReadMouse().Wait();c.Scan().Wait();Ok("Superstrike: description does not grow",c.Info.Kind==kind);
  using(var one=new LogiSession(new SimBus{Logi=s},new SimBus{Logi=s,Mouse=false,Keyboard=false}.List().First(d=>d.IsLogi))){one.Prepare();var i=one.Info;one.Read();string k1=i.Kind;one.Read();Ok("Superstrike: reading twice in one session",i==one.Info&&i.Kind==k1&&i.Extras.Length==8);}
  s.Deaf=true;put(c,p=>p.With("actL",2));Ok("Superstrike: ignored change reported",c.Bad&&c.Base.Ask("actL",0)==10);
  s=strike();s.Tune[0][0]=0;c=make(s);Ok("Superstrike: odd value not offered, others are",c.Ms!=null&&!keys(c).Contains("actL")&&keys(c).Contains("actR"));put(c,p=>p.With("hapL",1));Ok("Superstrike: and left as it is",!c.Bad&&s.Tune[0].SequenceEqual(new byte[]{0,8,4}));s=strike();s.Top=new byte[3];c=make(s);Ok("Superstrike: no limits, nothing offered",c.Ms!=null&&c.Info.Extras.Length==0);
  s=strike();s.Top=new byte[]{40,20,0};s.Tune[0][2]=0;s.Tune[1][2]=0;c=make(s);Ok("Superstrike: no haptics, not offered",keys(c)=="actL,actR,rapidL,rapidR,rtL,rtR");

  // lift-off counts from 1 on these: 1 low, 2 medium, 3 high
  foreach(int m in new[]{7,8}){s=new SimLogi.State{Memory=m,Lod=3};c=make(s);Ok("Logitech memory "+m+": lift-off high",c.Base.LOD==2);put(c,p=>{p.DPI=1600;return p;});Ok("Logitech memory "+m+": kept while DPI changes",!c.Bad&&s.Lod==3&&s.Dpi==1600);put(c,p=>{p.LOD=0;return p;});Ok("Logitech memory "+m+": lift-off low",!c.Bad&&s.Lod==1);}
  s=new SimLogi.State{Memory=7,Lod=0};c=make(s);Ok("Logitech: unknown lift-off not offered",c.Ms!=null&&c.Info.Lods==null);put(c,p=>{p.DPI=400;return p;});Ok("Logitech: and sent back as it was",!c.Bad&&s.Lod==0&&s.Dpi==400);

  s=new SimLogi.State{Status=0x04,Snap=0};c=make(s);Ok("Logitech: angle snapping and switch mode",keys(c)=="snap,switch"&&c.Base.Ask("switch",9)==0);s.Log.Clear();put(c,p=>p.With("snap",1).With("switch",1));Ok("Logitech: exact bytes, surface bits kept",!c.Bad&&s.Snap==1&&s.Status==5&&s.Log.Contains("01-08-1A-01-00-00-00-00-00")&&s.Log.Contains("01-09-1A-00-05-00-01-00-00"));
  c.SaveMouse();put(c,p=>p.With("snap",0));c.LoadMouse();Ok("Logitech: kept in a profile",c.Dirty&&c.Draft.Ask("snap",9)==1);Ok("Logitech: odd angle snapping not offered",make(new SimLogi.State{Snap=3}).Info.Extras.Length==0);
  Ok("Logitech: status bits without meaning not offered",make(new SimLogi.State{Extended=false,Status=0}).Info.Extras.Length==0);Ok("Logitech: G309 told by its number",keys(make(new SimLogi.State{Extended=false,Status=1,Model=new byte[]{0xB0,0x3C,0x40,0xB1,0,0}}))=="switch");
  s=new SimLogi.State{Rate=8000};c=make(s);Ok("Logitech: a receiver is asked for its own rates",c.Base.Polling==8000&&c.Info.Rates.Last()==8000&&s.Log.Any(l=>l.StartsWith("01-04-1A-01"))&&s.Log.Any(l=>l.StartsWith("01-04-2A-01")));put(c,p=>{p.DPI=1600;return p;});Ok("Logitech: 8000 Hz survives another change",!c.Bad&&s.Rate==8000&&c.Base.Polling==8000);
 }
}
