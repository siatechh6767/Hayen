// Akko, MonsGeek and Attack Shark magnetic keyboards on RongYuan firmware, against a simulated device that checks every message.
using System;using System.Collections.Generic;using System.Linq;using Hayen;
static class RongYuanHallTests{
 public static readonly Device[] Devices={new SimRongYuanKeys().Device,new SimRongYuanKeys(2844){Pid=0x502D}.Device,new SimRongYuanKeys(3779){Vid=0x38EE,Pid=1}.Device};
 static readonly string[] Reads={"80","83","84","85","87","89","8A","8F","E5","E6"},Sets={"03","07","65","0A"};
 static List<string> Writes(SimRongYuanKeys s){return s.Log.Where(x=>!Reads.Contains(x.Substring(0,2))).ToList();}
 static Dictionary<int,byte[]> Copy(SimRongYuanKeys s){return s.Tab.ToDictionary(x=>x.Key,x=>(byte[])x.Value.Clone());}
 /// Every table is as before, except at these places (table * 1000 + byte).
 static bool Only(Dictionary<int,byte[]> a,SimRongYuanKeys s,params int[] at){return a.All(t=>Enumerable.Range(0,t.Value.Length).All(i=>at.Contains(t.Key*1000+i)?t.Value[i]!=s.Tab[t.Key][i]:t.Value[i]==s.Tab[t.Key][i]));}
 public static void Run(Action<string,bool> Ok){
  var all=new List<SimRongYuanKeys>();Func<SimRongYuanKeys,Core> make=x=>{all.Add(x);return HallTests.Make(x);};
  var s=new SimRongYuanKeys(2704);var c=make(s); // slots: W 14, A 9, S 15, D 21, Q 8
  Ok("RongYuan: found, 81 keys and Fn drawn, knob left out",c.Kb!=null&&c.Def.Keys.Count==82&&c.Def.Name=="Akko MOD007S V3 HE UK"&&c.Def.Model=="2704"&&c.Def.Keys.Count(k=>k.Label=="Fn")==1);
  Ok("RongYuan: published identify and table frames",s.Log[0].StartsWith("8F-00-00-00-00-00-00-70")&&s.Log.Any(x=>x.StartsWith("E5-00-01-00-00-00-00-19")));
  Ok("RongYuan: connecting only reads",Writes(s).Count==0&&s.Log.Count>20);
  var older=new SimRongYuanKeys(2704){Version=0x400,Radio=0x400};older.Fill(200);
  Ok("RongYuan: confirmed model needs no permission, others and other firmware do",c.Trusted&&!make(new SimRongYuanKeys()).Trusted&&!make(new SimRongYuanKeys(2844)).Trusted&&!make(older).Trusted);
  Ok("RongYuan: 0.005 mm counts and limits",HallTests.At(c,"W").Act==2000&&HallTests.At(c,"W").Down==500&&c.Mag.Step==5&&c.Mag.MinAct==100&&c.Mag.MaxAct==3300&&c.Mag.HasRelease&&!c.Mag.HasTop);

  var was=Copy(s);s.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=1000;t.Rel=800;t.Rapid=true;t.Down=300;t.Up=150;return t;});var w=Writes(s);
  Ok("RongYuan: one key, exact frames",w.Count==5&&w[0]=="65-00-00-0E-00-00-00-8C-C8-00-00"&&w[1]=="65-01-00-0E-00-00-00-8B-A0-00-00"&&w[2]=="65-02-00-0E-00-00-00-8A-3C-00-00"&&w[3]=="65-03-00-0E-00-00-00-89-1E-00-00"&&w[4]=="65-07-00-0E-01-00-00-84-80-00-00");
  Ok("RongYuan: read back, stored once, no other key touched",!c.Bad&&!c.MagDirty&&s.Commits==1&&HallTests.At(c,"W").Rapid&&HallTests.At(c,"W").Up==150&&Only(was,s,28,29,1028,1029,2028,3028,7014));
  s.Log.Clear();HallTests.Put(c,new[]{"W"},t=>t);Ok("RongYuan: no change writes nothing",Writes(s).Count==0);
  c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(false);HallTests.Put(c,new[]{"W"},t=>{t.Act=1500;return t;});Ok("RongYuan: cancel sends nothing",s.Log.Count==0&&c.MagDirty);c.ResetSwitches();c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(true);

  // the same-side pair, both ways round
  HallTests.Put(c,new[]{"A"},t=>{t.Rapid=true;return t;});was=Copy(s);s.Log.Clear();HallTests.Pair(c,"D","A",0);w=Writes(s);
  Ok("RongYuan: SOCD pair joined, rapid trigger kept",!c.Bad&&!c.MagDirty&&c.MagBase.Pairs.Count==1&&s.Tab[7][9]==0x87&&s.Tab[7][21]==7&&s.Tab[9][9]==21&&s.Tab[9][21]==9&&w.Count==4&&Only(was,s,7009,7021,9009,9021)&&c.Mag.Modes.Length==1);
  HallTests.Put(c,new[]{"A"},t=>{t.Rapid=false;return t;});Ok("RongYuan: rapid trigger off keeps the pair",s.Tab[7][9]==7&&c.MagBase.Pairs.Count==1);
  c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();Ok("RongYuan: SOCD pair removed",!c.Bad&&c.MagBase.Pairs.Count==0&&s.Tab[7][9]==0&&s.Tab[7][21]==0&&s.Tab[9][9]==255&&s.Tab[9][21]==255);
  s.Tab[7][15]=0x82;c.Scan().Wait();s.Log.Clear();HallTests.Pair(c,"W","S",0);Ok("RongYuan: key with another job refused before any write",c.Bad&&Writes(s).Count==0&&s.Tab[7][15]==0x82);c.ResetSwitches();
  HallTests.Put(c,new[]{"S"},t=>{t.Rapid=false;t.Act=1200;return t;});Ok("RongYuan: the other job survives a change",!c.Bad&&s.Tab[7][15]==2&&s.Tab[0][30]==240);

  foreach(int at in new[]{0,2}){was=Copy(s);s.Writes=0;s.RefuseAt=at;HallTests.Put(c,new[]{"Q"},t=>{t.Act=900;t.Rel=700;t.Down=200;return t;});Ok("RongYuan: refused write "+at+" puts the old values back",c.Bad&&Only(was,s));s.RefuseAt=-1;c.ResetSwitches();}
  was=Copy(s);s.Writes=0;s.IgnoreAt=1;HallTests.Put(c,new[]{"Q"},t=>{t.Act=900;t.Rel=700;t.Down=200;return t;});Ok("RongYuan: lost write noticed and undone",c.Bad&&Only(was,s));s.IgnoreAt=-1;c.ResetSwitches();
  s.Tab[0][16]=100;s.Log.Clear();HallTests.Put(c,new[]{"Q"},t=>{t.Act=900;return t;});Ok("RongYuan: changed elsewhere, so not written",c.Bad&&Writes(s).Count==0);

  s.Log.Clear();c.SetRate(8000).Wait();w=Writes(s);Ok("RongYuan: 8000 Hz",c.Board.Rates.Length==7&&s.Rate==0&&c.Board.Rate==8000&&w.Count==1&&w[0].StartsWith("03-00-00-00-00-00-00-FC"));
  s.Broken=true;c.SetRate(1000).Wait();Ok("RongYuan: rate not accepted is reported",c.Bad&&c.Board.Rate==8000);s.Broken=false;
  Ok("RongYuan: light read",c.Board.Lights[0].Effect==4&&c.Board.Lights[0].Speed==3&&c.Board.Lights[0].Bright==3&&c.Board.Lights[0].Many);
  s.Log.Clear();HallTests.Light(c,l=>{l.Bright=2;return l;});w=Writes(s);Ok("RongYuan: brightness alone, direction and colour kept",!c.Bad&&w.Count==1&&w[0].StartsWith("07-04-01-02-17-FF-00-00-DB"));
  HallTests.Light(c,l=>{l.Effect=1;l.Many=false;l.Hue=170;l.Sat=255;l.Speed=0;return l;});Ok("RongYuan: solid blue in the Akko numbering",!c.Bad&&s.Light[0]==1&&s.Light[1]==4&&s.Light[3]==8&&s.Light[6]==255&&s.Light[4]<5);
  HallTests.Light(c,l=>{l.Sat=0;return l;});Ok("RongYuan: white uses the maker's value",!c.Bad&&s.Light[4]==250&&s.Light[5]==250&&s.Light[6]==242&&c.Board.Lights[0].Sat==0);
  var keep=(byte[])s.Light.Clone();s.Broken=true;HallTests.Light(c,l=>{l.Effect=2;return l;});Ok("RongYuan: light not accepted is reported",c.Bad&&s.Light.SequenceEqual(keep));s.Broken=false;

  // units
  s=new SimRongYuanKeys(2844){Pid=0x502D,Version=5};c=make(s);Ok("R82 HE: 0.005 mm whatever version it states, Attack Shark page",c.Def.Name=="Attack Shark R82 HE"&&HallTests.At(c,"W").Act==2000&&c.Board.Url=="https://attackshark.com/");
  c.MarkAll(new[]{HallTests.Key(c,"W")});c.EditTune(t=>{t.Act=1335;return t;});s.Log.Clear();c.ApplySwitches().Wait();Ok("R82 HE: nothing is sent before the owner allows it",s.Log.Count==0);
  HallTests.Put(c,new[]{"W"},t=>{t.Act=1335;t.Rel=1000;return t;});Ok("R82 HE: captured example, 1.335 mm is 267 counts",!c.Bad&&s.Tab[0][28]==0x0B&&s.Tab[0][29]==1);
  HallTests.Light(c,l=>{l.Many=true;return l;});Ok("Attack Shark: many colours is number 8",!c.Bad&&s.Light[3]==0x18);
  c=make(new SimRongYuanKeys());Ok("M1 V5 TMR: firmware 4.08 counts 0.01 mm",c.Def.Name=="MonsGeek M1 V5 TMR"&&c.Mag.Step==10&&HallTests.At(c,"W").Act==2000&&c.Mag.MaxAct==3400);
  s=new SimRongYuanKeys(2949){Version=0x205};s.Fill(20);c=make(s);Ok("firmware before 3.00 counts 0.1 mm",c.Mag.Step==100&&HallTests.At(c,"W").Act==2000);
  Func<int,int,Core> z=(prec,act)=>{var x=new SimRongYuanKeys(3779){Vid=0x38EE,Pid=1,Precision=prec};x.Fill(act);return make(x);};
  Ok("stated units 0.01, 0.005 and 0.001 mm",HallTests.At(z(0,200),"W").Act==2000&&HallTests.At(z(1,400),"W").Act==2000&&HallTests.At(z(2,2000),"W").Act==2000);
  c=z(2,2003);s=all.Last();HallTests.Put(c,new[]{"W"},t=>{t.Act=1500;return t;});Ok("0.001 mm board: written in its own counts",!c.Bad&&s.Tab[0][28]==0xDC&&s.Tab[0][29]==5&&s.Tab[0][16]==0xD3);
  c=z(-1,400);Ok("unit not stated: drawn, page offered, no values and no editing",c.Kb==null&&!c.Items[0].Ready&&c.Items[0].Url=="https://web.akkogear.com/");
  c=make(new SimRongYuanKeys(2949){Version=0x509,Radio=0x408});Ok("versions disagree about the unit: no editing",c.Kb==null&&c.Items[0].Url!=null);
  s=new SimRongYuanKeys(2949){Version=5};c=make(s);Ok("impossible distances: no editing",c.Kb==null&&c.Items[0].Url!=null);
  s=new SimRongYuanKeys(2949){Version=0x408,Radio=0x407};s.Fill(200);c=make(s);Ok("radio version of the same family is fine",c.Mag!=null&&!c.Board.View);

  // older generation
  s=new SimRongYuanKeys(1466){Pid=0x502D,Version=0x300,Precision=-2,Profile=2};foreach(int t in new[]{0,1,2,3,6})s.Tab[t]=Enumerable.Repeat((byte)(t==6?37:t<2?19:4),128).ToArray();s.Tab[7][14]=0x80;c=make(s);
  Ok("K85 (older generation): values shown, page offered, no editing",c.Def.Name=="Attack Shark K85"&&c.Board.View&&!c.Trusted&&HallTests.At(c,"W").Act==2000&&HallTests.At(c,"W").Down==500&&HallTests.At(c,"W").Bottom==200&&HallTests.At(c,"W").Rapid&&!HallTests.At(c,"A").Rapid&&c.Mag.MaxPairs==0);
  s.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=1000;return t;});Ok("K85 (older generation): nothing written",Writes(s).Count==0);
  bool stop=false;try{c.Mag.Write(new SimBus{Keyboard=false,Mouse=false,Fake=s},s.Device,c.MagBase.Copy(),c.MagBase);}catch{stop=true;}Ok("K85 (older generation): the driver itself refuses",stop&&Writes(s).Count==0);

  s=new SimRongYuanKeys(3334);c=make(s);Ok("known by name only: drawn with the page, no editing",c.Items[0].Name=="Attack Shark K85"&&c.Kb==null&&c.Items[0].Url=="https://attackshark.com/");
  foreach(int id in new[]{1168,1724,34463}){s=new SimRongYuanKeys(id);c=make(s);Ok("model "+id+" is unknown: only asked who it is",c.Kb==null&&c.Items.Count==1&&c.Items[0].Name=="USB Gaming Keyboard"&&s.Log.All(x=>x.StartsWith("8F"))&&s.Log.Count==1);}
  s=new SimRongYuanKeys(2704){Deaf=true};c=make(s);Ok("no answer: nothing but the question",c.Kb==null&&s.Log.All(x=>x.StartsWith("8F")));
  s=new SimRongYuanKeys(2704){Lag=1};c=make(s);Ok("late answers are not mistaken for others",c.Kb!=null&&c.Def.Keys.Count==82&&HallTests.At(c,"W").Act==2000&&HallTests.At(c,"W").Down==500&&!HallTests.At(c,"W").Rapid);
  s=new SimRongYuanKeys(2704);c=make(s);s.Id=2844;s.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=1000;return t;});c.SetRate(8000).Wait();HallTests.Light(c,l=>{l.Bright=1;return l;});Ok("another keyboard on the same plug gets no writes",c.Bad&&Writes(s).Count==0);
  Func<Action<Device>,bool> owned=f=>{var d=new SimRongYuanKeys().Device;f(d);return RongYuanHalls.List.Any(h=>h.Owns(d));};
  Ok("mice, receivers and other interfaces are not touched",owned(d=>{})&&!owned(d=>d.Product=0x402D)&&!owned(d=>d.Product=0x5007)&&!owned(d=>d.Product=0x5038)&&!owned(d=>d.Feature=0)&&!owned(d=>d.Page=0xFF00)&&!owned(d=>d.Usage=1)&&!owned(d=>d.Vendor=0x3150));

  // keys: which key does what
  Func<SimRongYuanKeys,byte[][]> maps=x=>x.Maps.Select(m=>(byte[])m.Clone()).ToArray();
  // Every entry of every profile and layer is as before, except one key of the base layer in use.
  Func<byte[][],SimRongYuanKeys,int,bool> kept=(a,x,slot)=>{for(int t=0;t<16;t++)for(int i=0;i<512;i++)if(!(t==x.Profile*4&&i/4==slot)&&a[t][i]!=x.Maps[t][i])return false;return true;};
  Func<Core,int,BoardKey> at0=(k,slot)=>k.Def.Keys.First(x=>x.Col==slot);Action<Core,int,int> put=(k,slot,to)=>{if(!k.Trusted)k.Trust().Wait();k.Pick(at0(k,slot));k.ReadKey().Wait();k.SetTarget(to);k.WriteKey().Wait();};
  Func<Core,string> face=k=>string.Join(" ",k.Def.Keys.OrderBy(x=>x.Col).Select(x=>x.Col+":"+x.X+","+x.Y+","+x.W+x.Label));
  s=new SimRongYuanKeys(2704){Profile=2}.Iso();c=make(s);string shape=face(c);
  Ok("RongYuan keys: offered on the confirmed board, one layer, connecting only reads",c.Trusted&&c.Board.Remap&&c.Layers==1&&c.Def.Keys.Count==83&&Writes(s).Count==0&&c.LabelOf(at0(c,14))=="W"&&c.LabelOf(at0(c,65))=="Fn");
  var had=maps(s);s.Log.Clear();put(c,14,14);w=Writes(s);
  Ok("RongYuan keys: W to K, exact frame in the profile in use",!c.Bad&&c.Current==14&&w.Count==1&&w[0]=="0A-02-0E-00-04-01-00-E0-00-00-0E"&&s.Maps[8][58]==14&&kept(had,s,14)&&c.LabelOf(at0(c,14))=="K");
  c.UndoKey().Wait();Ok("RongYuan keys: undo",!c.Bad&&s.Maps.Select((m,i)=>m.SequenceEqual(had[i])).All(x=>x));
  put(c,14,0xE1);Ok("RongYuan keys: a modifier is an ordinary code",!c.Bad&&s.Map[58]==0xE1&&s.Map[57]==0&&kept(had,s,14));
  put(c,4,20);Ok("RongYuan keys: Shift to Q",!c.Bad&&s.Map[18]==20);put(c,5,7);put(c,9,26); // now W=Shift, Shift=Q, Ctrl=D, A=W
  c.Scan().Wait();Ok("RongYuan keys: the drawing stays after a remap, labels follow",face(c)==shape&&c.Board.Remap&&c.LabelOf(at0(c,9))=="W"&&c.LabelOf(at0(c,14))=="Shift");
  var again=make(s);Ok("RongYuan keys: the same drawing on a new start",face(again)==shape&&again.Board.Remap);
  was=Copy(s);HallTests.Put(c,new[]{"W"},t=>{t.Act=1000;return t;});Ok("RongYuan keys: switch settings still go to the real key",!c.Bad&&Only(was,s,28,29,1028,1029));
  was=Copy(s);HallTests.Pair(c,"A","D",0);Ok("RongYuan keys: SOCD still joins the real keys",!c.Bad&&Only(was,s,7009,7021,9009,9021)&&s.Tab[9][9]==21);
  s.Log.Clear();put(c,9,5);Ok("RongYuan keys: a key in a SOCD pair is refused before any write",c.Current==Codes.Other&&Writes(s).Count==0);
  foreach(byte job in new byte[]{2,3,4,5,0x82}){s.Tab[7][15]=job;s.Log.Clear();put(c,15,5);bool no=false;try{c.Board.Keys.Set(new SimBus{Keyboard=false,Mouse=false,Fake=s},s.Device,0,15,5);}catch{no=true;}Ok("RongYuan keys: key with job "+job+" refused",no&&c.Current==Codes.Other&&Writes(s).Count==0);}
  s.Tab[7][15]=0x80;put(c,15,5);Ok("RongYuan keys: rapid trigger is no obstacle",!c.Bad&&s.Map[62]==5&&s.Tab[7][15]==0x80);
  s.Log.Clear();put(c,65,5);Ok("RongYuan keys: Fn is refused",c.Current==Codes.Fn&&Writes(s).Count==0);
  foreach(var x in new[]{new byte[]{9,1,3,0},new byte[]{0,0xE0,6,0},new byte[]{3,0,0xE9,0},new byte[]{0,0,2,0},new byte[]{255,255,255,255},new byte[]{0,0,0,0}}){x.CopyTo(s.Map,20*4);s.Log.Clear();put(c,20,5);Ok("RongYuan keys: entry "+BitConverter.ToString(x)+" is left alone",!Codes.Basic(c.Current)&&Writes(s).Count==0&&s.Map.Skip(80).Take(4).SequenceEqual(x));}
  Ok("RongYuan keys: emptied key keeps its place",face(make(s))==shape);

  // save and restore
  s=new SimRongYuanKeys(2704).Iso();c=make(s);had=maps(s);c.SaveKeyboard().Wait();put(c,14,5);put(c,59,6);put(c,0,57);s.Log.Clear();c.RestoreKeyboard().Wait();
  Ok("RongYuan keys: a saved layout comes back with three writes",!c.Bad&&Writes(s).Count==3&&s.Maps.Select((m,i)=>m.SequenceEqual(had[i])).All(x=>x));

  // failures
  s.KeyWrites=0;s.KeyRefuseAt=0;put(c,14,5);Ok("RongYuan keys: refused write reported, old value kept",c.Bad&&s.Map.SequenceEqual(had[0]));s.KeyRefuseAt=-1;
  s.KeyWrites=0;s.KeyIgnoreAt=0;put(c,14,5);Ok("RongYuan keys: lost write noticed",c.Bad&&s.Map.SequenceEqual(had[0]));s.KeyIgnoreAt=-1;
  s.KeyWrites=0;s.KeySpoilAt=0;put(c,14,5);Ok("RongYuan keys: wrong value noticed and undone",c.Bad&&s.KeyWrites==2&&s.Map.SequenceEqual(had[0]));s.KeySpoilAt=-1;
  s.Front=true;put(c,14,5);Ok("RongYuan keys: the code may come back in the first place",!c.Bad&&s.Map[57]==5&&s.Map[58]==0);put(c,14,6);Ok("RongYuan keys: and such a key can be changed again",!c.Bad&&s.Map[57]==6);
  s.KeyWrites=0;s.KeySpoilAt=0;s.Front=false;put(c,14,7);Ok("RongYuan keys: old bytes come back exactly",c.Bad&&s.Map[57]==6&&s.Map[58]==0);s.KeySpoilAt=-1;
  c.Pick(at0(c,14));c.ReadKey().Wait();s.Id=2872;s.Log.Clear();c.SetTarget(9);c.WriteKey().Wait();Ok("RongYuan keys: another keyboard on the same plug gets no key",c.Bad&&Writes(s).Count==0);

  // where it is offered
  s=new SimRongYuanKeys();c=make(s);Ok("M1 V5 TMR: keys offered, but only after the owner agrees",c.Board.Remap&&!c.Trusted&&c.Def.Keys.Count==82);
  c.Pick(at0(c,14));c.ReadKey().Wait();c.SetTarget(5);s.Log.Clear();c.WriteKey().Wait();Ok("M1 V5 TMR: nothing is sent before",Writes(s).Count==0);
  put(c,14,5);w=Writes(s);Ok("M1 V5 TMR: frame of the maker's page",!c.Bad&&w.Count==1&&w[0]=="0A-00-0E-00-00-01-00-E6-00-00-05");
  s=new SimRongYuanKeys(2949){Version=0x408,Lag=1};s.Fill(200);c=make(s);had=maps(s);put(c,14,5);Ok("late answers: the right key is changed",!c.Bad&&s.Map[58]==5&&kept(had,s,14));
  s=new SimRongYuanKeys(2949);new byte[]{0,0,80,0}.CopyTo(s.Map,90*4);c=make(s);Ok("a knob that types a key is not drawn over it",c.Board.Remap&&c.Def.Keys.Count==82);
  s=new SimRongYuanKeys(2704){Version=0x50A}.Iso();c=make(s);Ok("confirmed board, untried firmware: no keys, the rest works",c.Trusted&&!c.Board.Remap&&c.Mag!=null&&c.Def.Keys.Count==83);
  s=new SimRongYuanKeys(2704);c=make(s);Ok("keys where the model has none: drawn as reported, not offered",!c.Board.Remap&&c.Mag!=null&&c.Def.Keys.Count==82);
  foreach(int id in new[]{2844,2902,2648}){s=new SimRongYuanKeys(id){Pid=0x502D};c=make(s);Ok("model "+id+": real places unknown, keys not offered",c.Mag!=null&&!c.Board.View&&!c.Board.Remap&&Writes(s).Count==0);}
  s=new SimRongYuanKeys(1466){Pid=0x502D,Version=0x300,Precision=-2};foreach(int t in new[]{0,1,2,3,6})s.Tab[t]=Enumerable.Repeat((byte)(t==6?37:t<2?19:4),128).ToArray();c=make(s);Ok("older generation: keys not offered",c.Board.View&&!c.Board.Remap);
  s=new SimRongYuanKeys(2704).Iso();var bus=new SimBus{Keyboard=false,Mouse=false,Fake=s};var df=RongYuanKeys.Layout(bus,s.Device);var bd=RongYuanKeys.Board(bus,s.Device,df);s.Blind=true;bool blind=false;try{bd.Keys.Read(bus,s.Device,0,128);}catch{blind=true;}
  Ok("key table unreadable: an error, and switches still read",blind&&bd.Mag.Read(bus,s.Device).Tunes.Length==83);

  Ok("reset, calibration and firmware commands never sent",all.SelectMany(x=>x.Log).All(x=>Reads.Contains(x.Substring(0,2))||Sets.Contains(x.Substring(0,2))));
 }}
