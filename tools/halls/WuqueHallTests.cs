// Wuque Studio BABAO60 HE and relatives against a simulated one.
using System;using System.Collections.Generic;using System.Linq;using System.Threading.Tasks;using Hayen;
static class WuqueHallTests{
 public static readonly Device[] Devices={new SimWuqueKeys().Device,new SimWuqueKeys(0x1B0A).Device,new SimWuqueKeys(0x1B09).Device,new SimWuqueKeys(0x75D4).Device,new SimWuqueKeys(0x75D2).Device};
 static bool IsRead(string x){return new[]{"01-01","01-02","01-03","03-01","03-06","04-01"}.Contains(x.Substring(0,5))||new[]{"02-04-01","02-05-00","02-05-01","02-0C-00"}.Contains(x.Substring(0,8));}
 static bool IsWrite(string x){return x.StartsWith("04-02")||x.StartsWith("02-02-02")||x.StartsWith("02-05-02");}
 static bool Same(Dictionary<int,byte[]> a,Dictionary<int,byte[]> b,params int[] but){return a.All(x=>but.Contains(x.Key)||x.Value.SequenceEqual(b[x.Key]));}
 public static void Run(Action<string,bool> Ok){
  var f=new SimWuqueKeys();var c=HallTests.Make(f);var fresh=new SimWuqueKeys().Ram;var every=new List<List<string>>{f.Log};Func<string[]> sent=()=>f.Log.Where(x=>!IsRead(x)).ToArray();
  Ok("Wuque: found, 61 keys drawn from its default keymap",c.Kb!=null&&c.Def.Name=="Wuque BABAO60 HE"&&c.Def.Keys.Count==61&&c.Def.Keys.Count(k=>k.Label=="Fn")==1&&HallTests.Key(c,"Esc")==21);
  Ok("Wuque: connecting only reads",f.Log.Count>0&&f.Log.All(IsRead));Ok("Wuque: published read frame of the Esc key",f.Log.Contains("04-01-01-00"+string.Concat(Enumerable.Repeat("-00",24))));
  Ok("Wuque: captured record decoded",c.MagBase.Tunes.All(t=>t.Act==2000&&!t.Rapid&&t.Down==300&&t.Up==300&&t.Top==200&&t.Bottom==200)&&c.Mag.MaxAct==3450&&c.Mag.MinRt==10&&c.Mag.MaxDead==1000&&c.Mag.HasTop&&c.Mag.HasBottom);
  Ok("Wuque: only what the authors changed on hardware is offered",c.Mag.MaxPairs==0&&c.Mag.Modes.Length==0&&c.Board.Zones.Count==0);Ok("Wuque: every model asks its owner first",!c.Def.Safe&&!c.Trusted);c.Trust().Wait();
  Ok("Wuque: rates come from the keyboard",c.Board.Rate==8000&&c.Board.Rates.SequenceEqual(new[]{250,500,1000,2000,4000,8000}));
  int w=2*21+2;f.Log.Clear();c.Ask=(h,t,o)=>Task.FromResult(false);HallTests.Put(c,new[]{"W"},t=>{t.Act=1200;return t;});Ok("Wuque: cancel writes nothing",sent().Length==0&&c.MagDirty);c.Ask=(h,t,o)=>Task.FromResult(true);c.ResetSwitches();c.ApplySwitches().Wait();Ok("Wuque: no change, nothing sent",sent().Length==0);
  HallTests.Put(c,new[]{"W"},t=>{t.Act=1200;return t;});Ok("Wuque: travel alone, then saved",sent().Length==2&&sent()[0].StartsWith("04-02-02-02-00-B0-04-B0-04-F4-01-2C-01-2C-01-C8-00-C8-00-00-00-B0-37-7A-0D-80-55")&&sent()[1].StartsWith("02-02-02-00")&&!c.Bad&&!c.MagDirty);
  f.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=1000;t.Rapid=true;t.Down=150;t.Up=100;t.Top=100;t.Bottom=300;return t;});
  Ok("Wuque: rapid trigger and dead zones, switch data kept",sent()[0].StartsWith("04-02-02-02-01-E8-03-E8-03-E8-03-96-00-64-00-64-00-2C-01-00-00-B0-37-7A-0D-80-55")&&!c.Bad&&!c.MagDirty&&HallTests.At(c,"W").Rapid);
  Ok("Wuque: other keys untouched, everything in flash",Same(f.Ram,fresh,w)&&Same(f.Flash,f.Ram));
  f.Ram[w][0]=2;f.Flash[w][0]=2;c.Scan().Wait();f.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Down=200;return t;});Ok("Wuque: the other kind of rapid trigger is kept",f.Ram[w][0]==2&&f.Ram[w][7]==200&&!c.Bad);
  HallTests.Put(c,new[]{"W"},t=>{t.Rapid=false;return t;});Ok("Wuque: rapid trigger off keeps the shown press point",f.Ram[w][0]==0&&HallTests.At(c,"W").Act==1000&&!c.Bad);
  f.Tied=false;f.Ram[w][3]=0x20;f.Ram[w][4]=3;c.Scan().Wait();HallTests.Put(c,new[]{"W"},t=>{t.Act=600;return t;});Ok("Wuque: a release point of its own never ends up below the press point",f.Ram[w][3]==0x58&&f.Ram[w][4]==2&&!c.Bad);f.Tied=true;
  var was=f.Ram.ToDictionary(x=>x.Key,x=>(byte[])x.Value.Clone());f.Refuse=3*21+2;f.Log.Clear();HallTests.Put(c,new[]{"W","S"},t=>{t.Act=2500;return t;});Ok("Wuque: a refused key puts the earlier one back",c.Bad&&Same(f.Ram,was)&&!sent().Any(x=>x.StartsWith("02-02")));f.Refuse=-1;c.ResetSwitches();
  f.Deaf=3*21+2;HallTests.Put(c,new[]{"W","S"},t=>{t.Act=2500;return t;});Ok("Wuque: a value that does not stick is noticed and undone",c.Bad&&Same(f.Ram,was)&&HallTests.At(c,"W").Act==600);f.Deaf=-1;c.ResetSwitches();
  f.RefuseSave=1;HallTests.Put(c,new[]{"W"},t=>{t.Act=2500;return t;});Ok("Wuque: failed saving restores memory and flash",c.Bad&&Same(f.Ram,was)&&Same(f.Flash,was));f.RefuseSave=0;c.ResetSwitches();
  f.Log.Clear();c.SetRate(1000).Wait();Ok("Wuque: rate frame matches the published one",sent().Length==1&&sent()[0].StartsWith("02-05-02-03-00")&&c.Board.Rate==1000&&!c.Bad);f.Bounce=true;c.SetRate(4000).Wait();Ok("Wuque: rate confirmed although its answer was lost",f.Rate==1&&c.Board.Rate==4000&&!c.Bad);
  // remapping is not offered: the protocol's authors say key mapping is unfinished, and no source says what the layers mean
  var plan=string.Join("|",c.Def.Keys.Select(k=>k.Col+":"+k.X+":"+k.Y));f.Now[2,2]=5;f.Now[3,1]=82;c.Scan().Wait();Ok("Wuque: keys changed elsewhere do not move the drawing",string.Join("|",c.Def.Keys.Select(k=>k.Col+":"+k.X+":"+k.Y))==plan);
  Ok("Wuque: no remapping",!c.Board.Remap&&c.Board.Keys==null&&c.Layers==1);
  // other models and firmware
  foreach(int id in new[]{0x1B0A,0x1B09,0x75D4,0x75D2}){var g=new SimWuqueKeys(id);var e=HallTests.Make(g);every.Add(g.Log);bool safe=e.Def!=null&&e.Def.Safe;g.Log.Clear();e.MarkAll(new[]{HallTests.Key(e,"W")});e.EditTune(t=>{t.Act=900;return t;});e.ApplySwitches().Wait();bool still=g.Log.Count==0;e.Trust().Wait();e.ApplySwitches().Wait();Ok("Wuque: untested model asks first, then works "+id.ToString("X4"),!safe&&still&&g.Ram[w][1]==0x84&&g.Ram[w][2]==3&&!e.Bad);}
  var n=new SimWuqueKeys{Version=new byte[]{1,3,0,0}};var y=HallTests.Make(n);every.Add(n.Log);Ok("Wuque: other firmware asks first",y.Kb!=null&&!y.Def.Safe&&!y.Trusted);
  n=new SimWuqueKeys{NoDefault=true};n.Now[3,0]=224;y=HallTests.Make(n);every.Add(n.Log);Ok("Wuque: without a default keymap the current one is used, doubles drawn apart",y.Kb!=null&&y.Def.Keys.Count==61&&y.Def.Keys.Select(x=>x.X+":"+x.Y).Distinct().Count()==61);
  n=new SimWuqueKeys{BoardId=new byte[]{0,0x30,0,0x0D}};y=HallTests.Make(n);every.Add(n.Log);Ok("Wuque: wrong identity gets no writes",y.Kb==null&&n.Log.All(IsRead));n=new SimWuqueKeys{Run=255};y=HallTests.Make(n);every.Add(n.Log);Ok("Wuque: waiting for firmware, left alone",y.Kb==null&&n.Log.All(IsRead));
  n=new SimWuqueKeys(0x1B09){Axis=1};y=HallTests.Make(n);every.Add(n.Log);Ok("Wuque: not magnetic goes to the official page",y.Kb==null&&y.Items[0].Url=="https://drives-hid.wuquestudio.cn/"&&n.Log.All(IsRead));
  Func<int,int,int,Hall> of=(v,p,g)=>Hall.Of(new Device{Vendor=v,Product=p,Page=g,Usage=1,Input=65,Output=65});Ok("Wuque: product numbers count only under their own vendor",of(0x1CA6,0x75D4,0xFFB0)==null&&of(0x36B5,0x1B10,0xFFB0)==null&&of(0x1CA6,0x1B10,0xFF80)==null);
  Ok("Wuque: nothing outside the short list was ever sent",every.SelectMany(x=>x).All(x=>IsRead(x)||IsWrite(x)));
 }
}
