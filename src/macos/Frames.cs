using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
class Frames{
 static void Main(){
  Directory.CreateDirectory("MacSource/Art");
  int num=0;
  foreach(int mode in new int[]{0,1,2,3,4,5}){
   int count=new int[]{36,32,24,28,24,16}[mode];
   for(int i=0;i<count;i++){
    double u=(double)i/count, t=Math.PI*2*u;
    Panda p=new Panda();
    for(int j=0;j<80;j++)p.Tick(.01,800,500,new Rectangle(0,0,1800,1200),false);
    p.age=u*3;p.face=.42;p.look=.8;p.tilt=.38;p.tail=-1.02+.14*Math.Sin(t);p.pat=0;p.spin=u*360;
    if(mode==1){p.face=.94;p.gallopForMac();p.pace=1;p.phase=t;}
    if(mode==2){p.pat=Math.Sin(Math.PI*u);p.paw=1;p.ballX=40;p.ballY=17;}
    if(mode==3){p.nap=p.sit=1;p.face=0;p.age=u/.58;p.tail=-.55+.04*Math.Sin(t);}
    if(mode==4){p.drag=1;p.ballX=33;p.ballY=15;p.face=.55;p.phase=t;p.pace=.7;}
    int size=mode==5?64:256;
    using(var b=new Bitmap(size,size))using(var g=Graphics.FromImage(b)){
     if(mode==5)p.DrawBall(g,32,32,2);
     else {p.Paint(g,128,128,2);using(var mirror=new Bitmap(256,256))using(var mg=Graphics.FromImage(mirror)){mg.TranslateTransform(256,0);mg.ScaleTransform(-1,1);p.Paint(mg,128,128,2);mirror.Save("MacSource/Art/"+(160+num)+".png",ImageFormat.Png);}}
     b.Save("MacSource/Art/"+num++ +".png",ImageFormat.Png);
    }
   }
  }
 }
}

