using System;using System.Linq;using Hayen;using B=Hayen.Shapes.Build;
/// The pictures only: which build a name stands for.
static class ShapeTests{
 public static void Run(Action<string,bool> Ok,string dir){
  Action<string,B> is_=(n,b)=>Ok("shape: "+n+" is "+b,Shapes.Of(n)==b);
  is_("Ninjutso Ten Air",B.Plain);is_("Some Mouse",B.Plain);is_(null,B.Plain);is_("WLmouse Beast X",B.Holes|B.Frame);is_("WLmouse Beast Mini Pro",B.Holes|B.Frame);is_("WLmouse Beast X V2",B.Holes|B.Frame);is_("WLmouse Strider",B.Holes|B.Frame);is_("WLmouse Beast G",B.Plain);is_("WLmouse Beast Miao",B.Small|B.Holes|B.Frame);
  is_("G-Wolves Fenrir Pro",B.Ergo|B.Small|B.Holes);is_("G-Wolves HTS Plus",B.Holes);is_("G-Wolves HTS Plus Pro",B.Plain);is_("G-Wolves HSK Pro 4K",B.Small|B.Holes);is_("G-Wolves HSK Pro 2.0",B.Small);
  is_("HyperX Pulsefire Haste Wireless",B.Holes);is_("HyperX Pulsefire Haste 2 S",B.Plain);is_("Glorious Model O / O-",B.Holes);is_("Glorious Model D / D-",B.Ergo|B.Holes);is_("SteelSeries Aerox 3 Wireless",B.Holes);is_("SteelSeries Aerox 9 Wireless",B.Ergo|B.Holes);
  is_("Razer DeathAdder V3",B.Ergo);is_("Razer Naga Left-Handed Edition 2020",B.Plain);is_("Razer Viper V3 Pro",B.Plain);is_("Razer Viper Mini Signature Edition",B.Holes);is_("Logitech G502 X",B.Ergo);is_("Logitech G304",B.Plain);is_("MCHOSE G3 V3",B.Plain);is_("Zaunkoenig M2K",B.Small);is_("Attack Shark R5 Ultra",B.Holes);is_("Attack Shark X3",B.Plain);is_("ATK Z1 Ultimate 2.0",B.Ergo);is_("Zaopin Z1 PRO",B.Plain);
  Action<string,int> keys=(n,k)=>Ok("size: "+n+" has about "+k+" keys",Shapes.Size(n)==k);
  keys("CIDOO QK61",61);keys("Venom 60 HE",61);keys("AULA WIN68 HE",68);keys("Keychron K2 75%",82);keys("Wooting 80HE",87);keys("Epomaker G84 HE",82);keys("Something 98 Pro",98);keys("K108",104);keys("Razer Huntsman V3 Pro Mini",61);keys("Razer BlackWidow",87);keys("Board 2024",87);keys(null,87);
 }}
