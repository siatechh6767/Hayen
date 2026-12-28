// The settings only some mice have: Ten Air, profiles, and the list itself. Simulated devices only.
using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Threading.Tasks;using Hayen;
static class ExtraTests{
 public static void Run(Action<string,bool> Ok,string root){
  string dir=Path.Combine(root,"extra");Func<SimBus,Core> make=x=>{var k=new Core(x,dir);k.Catalog.Online=()=>false;k.Ask=(h,t,o)=>Task.FromResult(true);k.Scan().Wait();return k;};
  var b=new SimBus{Keyboard=false};var c=make(b);Ok("Ten Air: mode, slam click and sleep offered",c.Info.Extras.Select(e=>e.Key).SequenceEqual(new[]{"mode","slam","sleep"})&&c.Base.Ask("mode",9)==0&&c.Base.Ask("slam",9)==1&&c.Base.Ask("sleep",9)==300&&!c.Dirty);
  Ok("Ten Air: reading them sends reads only",b.Log.All(l=>!new[]{"03","05","07","0B","0D","16","18","29"}.Contains(l.Substring(8,2))));
  c.Edit(c.Draft.With("mode",1));Ok("extra setting makes the draft dirty, not the base",c.Dirty&&c.Base.Ask("mode",9)==0);c.Edit(c.Draft.With("mode",0));Ok("and clean again",!c.Dirty);
  b.Log.Clear();c.Edit(c.Draft.With("mode",1).With("slam",2).With("sleep",120));c.ApplyMouse().Wait();Ok("Ten Air: written and read back",!c.Bad&&!c.Dirty&&b.Mode==1&&b.Slam==2&&b.Sleep==2&&b.Dpi==1600&&b.Log.Any(l=>l.StartsWith("FEAT 06-0B-00-00-01-00-01-01-01"))&&!b.Log.Any(l=>l.StartsWith("FEAT 06-05-")||l.StartsWith("FEAT 03-")));
  c.SaveMouse();b.Mode=0;b.Sleep=9;c.ReadMouse().Wait();Ok("read again shows the mouse",c.Base.Ask("mode",9)==0&&c.Base.Ask("sleep",9)==540);c.LoadMouse();Ok("profile keeps extra settings",c.Dirty&&c.Draft.Ask("mode",9)==1&&c.Draft.Ask("sleep",9)==120);
  var f=Directory.GetFiles(dir,"ten-air-native.json")[0];File.WriteAllText(f,"{\"DPI\":800,\"Polling\":1000,\"LOD\":1,\"Motion\":true,\"Hyper\":false,\"Snap\":false}");c.LoadMouse();Ok("profile from an older version still loads, extra settings stay",!c.Bad&&c.Draft.DPI==800&&c.Draft.Ask("sleep",9)==540);
  File.WriteAllText(f,"{\"DPI\":800,\"Polling\":1000,\"LOD\":1,\"More\":{\"mode\":77,\"nonsense\":5}}");c.LoadMouse();Ok("impossible values in a profile are ignored",!c.Bad&&c.Draft.Ask("mode",9)==0&&!c.Draft.More.ContainsKey("nonsense"));
  c=make(new SimBus{Keyboard=false,Plain=true});Ok("Ten Air: older firmware shows no extra settings",c.Info.Extras.Length==0&&c.Base.DPI==1600&&c.Info.Kind=="ten");
  var tm=new Extra{Key="sleep",Values=new[]{0,30,60,90}};Ok("times are readable",L.Now!="en"||tm.Show(0)=="Off"&&tm.Show(30)=="30 s"&&tm.Show(60)=="1 min"&&tm.Show(90)=="1 min 30 s");Ok("on and off is a switch, numbers are not",new Extra{Key="turbo",Values=Extra.OffOn}.Switch&&!new Extra{Key="debounce",Values=Extra.OffOn}.Switch&&!tm.Switch);
 }
}
