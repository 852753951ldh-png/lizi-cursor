using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.IO;
using System.Collections.Generic;
static class Tip {
 [StructLayout(LayoutKind.Sequential)]struct Info{public int icon,x,y;public IntPtr mask,color;}
 [DllImport("user32")]static extern bool SetSystemCursor(IntPtr h,uint id);
 [DllImport("user32")]static extern IntPtr LoadCursor(IntPtr h,IntPtr name);
 [DllImport("user32")]static extern IntPtr CopyIcon(IntPtr h);
 [DllImport("user32")]static extern IntPtr CreateIconIndirect(ref Info info);
 [DllImport("user32")]static extern bool GetIconInfo(IntPtr h,out Info info);
 [DllImport("user32")]static extern bool DestroyIcon(IntPtr h);
 [DllImport("gdi32")]static extern bool DeleteObject(IntPtr h);
 [DllImport("user32")]static extern bool SystemParametersInfo(uint a,uint b,IntPtr c,uint d);
 static IntPtr Create(){
  using(var b=new Bitmap(32,32)){
   using(var g=Graphics.FromImage(b)){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    g.FillEllipse(Brushes.FloralWhite,13,13,6,6);
    g.FillEllipse(Brushes.Black,14.5f,14.5f,3,3);
   }
   IntPtr h=b.GetHicon();Info info;
   try{if(!GetIconInfo(h,out info))return IntPtr.Zero;
    try{info.icon=0;info.x=info.y=16;return CreateIconIndirect(ref info);}
    finally{DeleteObject(info.mask);DeleteObject(info.color);}
   }finally{DestroyIcon(h);}
  }
 }
 static void Restore(ref IntPtr backup){
  if(backup==IntPtr.Zero)return;
  if(!SetSystemCursor(backup,32512))SystemParametersInfo(0x57,0,IntPtr.Zero,0);
  backup=IntPtr.Zero;
 }
 public static void Run(int pid){
  try{
   using(var owner=Process.GetProcessById(pid))
   using(var active=EventWaitHandle.OpenExisting("ChestnutTip"+pid))
   using(var guard=new Mutex(false,"ChestnutCursorGuard")){
    try{if(!guard.WaitOne(1500))return;}catch(AbandonedMutexException){}
    IntPtr backup=IntPtr.Zero;
    try{
     do{
      if(active.WaitOne(0)){
       if(backup==IntPtr.Zero){
        IntPtr saved=CopyIcon(LoadCursor(IntPtr.Zero,new IntPtr(32512)));
        if(saved!=IntPtr.Zero){
         IntPtr h=Create();
         if(h!=IntPtr.Zero&&SetSystemCursor(h,32512))backup=saved;
         else {DestroyIcon(saved);return;}
        }
       }
      }else Restore(ref backup);
     }while(!owner.WaitForExit(65));
    }finally{Restore(ref backup);guard.ReleaseMutex();}
   }
  }catch(ArgumentException){}catch(WaitHandleCannotBeOpenedException){}
 }
}



enum Gesture { Free, Text, Horizontal, Vertical, DownSlope, UpSlope, Move, Link, Point, Trim, Drag, Busy }
class Panda {
 public Gesture mode;
 Gesture lastMode;
 double pressure,action,stretchArm,gripX,gripY,across,along,handGap,pull,headLift;
 bool engaged;
 public double halfSpan=6;
 Gesture requested;
 double dwell,calmTime,handOff,oneHand,shoulder,holdX,holdY,gripWeight;
 double[] reachX=new double[2],reachY=new double[2],reachMix=new double[2];
 bool hasInput;
 public void SetMode(Gesture value){
  hasInput=true;
  if(value!=requested){requested=value;dwell=0;calmTime=0;}
 }
 void FilterGesture(double dt,double speed,bool held){
  if(!hasInput)return;
  dwell+=dt;
  calmTime=speed<195?calmTime+dt:0;
  if(requested==mode)return;
  if(held&&mode!=Gesture.Free&&requested==Gesture.Drag)return;
  if(requested==Gesture.Free){
   if(dwell>=(speed>320?.046:.105))mode=Gesture.Free;
   return;
  }
  if(held){if(dwell>=.045)mode=requested;return;}
  double wait=mode==Gesture.Free?.175:.115;
  if(dwell>=wait&&calmTime>=.065)mode=requested;
 }
 void Pose(double dt,double dx,double dy,bool held){
  FilterGesture(dt,len(dx,dy)*scale/dt,held);
  engaged=mode!=Gesture.Free;
  if(mode!=lastMode){
   if(engaged){rollTarget=Math.Round(roll/(2*pi))*2*pi;activity=0;wantTap=0;catchTimer=1;following=false;stun=0;}
   else {planted=false;settled=0;rest=0;trailX=lastX;trailY=lastY;}
   lastMode=mode;
  }
  handOff=mix(handOff,engaged?1:0,dt,.057);
  action=mix(action,handOff,dt,.054);
  shoulder=mix(shoulder,side,dt,.09);
  oneHand=mix(oneHand,mode==Gesture.Link||mode==Gesture.Point||mode==Gesture.Busy?1:0,dt,.065);
  pressure=mix(pressure,held?1:0,dt,.058);
  double a=0,b=1,g=8,h=0,near=3,lift=0;
  switch(mode){
   case Gesture.Text:g=C(halfSpan/scale*.62,5.5,10);near=2;lift=.6;break;
   case Gesture.Horizontal:a=1;b=0;g=7+pressure*2;h=5;near=3;lift=1;break;
   case Gesture.Vertical:g=8+pressure*2;near=4;lift=.3;break;
   case Gesture.DownSlope:a=.707;b=.707;g=11;near=3;h=3;lift=.65;break;
   case Gesture.UpSlope:a=.707;b=-.707;g=11;near=3;h=3;lift=.65;break;
   case Gesture.Move:a=1;b=0;g=9;h=6;near=1;lift=.65;break;
   case Gesture.Link:g=4;near=5;h=8-pressure*6;lift=.48;break;
   case Gesture.Point:g=6;near=8;h=7;lift=.55;break;
   case Gesture.Trim:g=8;near=5;h=2;lift=.3;break;
   case Gesture.Drag:a=1;b=0;g=6;near=5;h=11;lift=.85;break;
   case Gesture.Busy:g=5;near=9;h=6;break;
  }
  double rate=.074;
  across=mix(across,a,dt,rate);along=mix(along,b,dt,rate);
  handGap=mix(handGap,g,dt,rate);gripX=mix(gripX,near,dt,rate);gripY=mix(gripY,h,dt,rate);
  headLift=mix(headLift,lift,dt,rate);
  pull=mix(pull,C((dx*a+dy*b)/dt/430,-1,1),dt,.066);
 }

 public double x,y,vx,vy,face,depth,look,tilt,sit,nap,phase,pace,rest,age,roll,rollTarget,pat,drag,lean,flip;
 public double scale=1;
 public bool quiet=true,flat=true,toy=true;
 double trailX,trailY,anchorX,anchorY,settled,sightX,sightY,filteredSpeed;
 bool planted,asleep;
 public bool Planted {get{return planted;}}
 public int paw=1;
 public bool initialized,sample;
 double  lastX,lastY,restX,restY,side=1,activity,clickAge=10,turn,shaking,stun,blinkAt=2.2;
 int sign;
 Random random=new Random(39);
 const double pi=Math.PI;
 public static double C(double a,double l,double h){return Math.Max(l,Math.Min(a,h));}
 static double ease(double a){a=C(a,0,1);return a*a*(3-2*a);}
 static double mix(double a,double b,double dt,double t){return a+(b-a)*(1-Math.Exp(-dt/t));}
 static double len(double a,double b){return Math.Sqrt(a*a+b*b);}
 public double ballX,ballY,spin;
 // Paw contact and spin are independent of the system hotspot.
 double ballHold,playTime,lastNudge,rollSpeed,playLean,cuddle,ballPress;
 bool waitingForTap;
 public int touches;
 public double Contact {get{return ballHold;}}
 double travel,hitAge=5,approach,spinSpeed,aim=1,catchTimer=2,wantTap,holdOff;
 bool tapped,following;
 int direction=1;
 public void Click(int which){waitingForTap=false;direction=which;wantTap=.6;rest=0;}
 void Toy(double dt,double mx,double my,bool held,double dx,double dy,double speed){
  ballX=(mx-x)/scale;ballY=(my-y)/scale;
  hitAge+=dt;holdOff-=dt;wantTap-=dt;catchTimer+=dt;
  double gap=len(ballX,ballY-12);
  double reach=1-ease((gap-43)/10);
  if(toy&&(speed>95||gap>58))following=true;
  double movement=len(dx,dy);
  rollSpeed=mix(rollSpeed,movement/dt,dt,.074);
  double distance=Math.Abs(ballX);
  bool close=toy&&gap<47&&distance>17&&Math.Abs(ballY-15)<24&&nap<.4;
  if(toy){
   playTime+=dt;
   if(rest<.1)lastNudge=0;
   if(!held&&close&&holdOff<=0&&wantTap<=0&&
      ((rest>1.12&&lastNudge==0)||(rest>2.96&&lastNudge==1))){
    lastNudge++;waitingForTap=true;wantTap=.26;direction=(lastNudge==1?1:-1)*(ballX>=0?1:-1);
   }
   if(close&&!held&&wantTap<=0&&rollSpeed>18&&rollSpeed<225&&holdOff<=0&&playTime>.55){
    wantTap=.2;waitingForTap=true;direction=dx>=0?1:-1;
   }
  }
  bool free=Math.Abs(roll)<.03&&flip<.08;
  if(free&&gap<46&&Math.Abs(ballY-13)<24&&(!toy||close)&&
    ((wantTap>0&&(!quiet||holdOff<=0))||(toy&&following&&speed<68&&holdOff<=0&&!held))){
    bool click=wantTap>0;following=false;wantTap=0;playTime=0;
    catchTimer=0;clickAge=0;holdOff=.45;tapped=false;
    if(!click)direction=ballX>0?1:-1;
  }
  paw=ballX>0?1:-1;
  double lift=ease(catchTimer/.115),recover=1-ease((catchTimer-.15)/.22);
  pat=lift*recover*reach*(quiet&&!toy?.57:1);
  if(!tapped&&catchTimer>=.115){
   tapped=true;
   if(free&&pat>.82&&gap<=45&&Math.Abs(ballY-13)<24){
    hitAge=0;spinSpeed=direction*(waitingForTap?620:1200);waitingForTap=false;touches++;
   }
  }
  drag=mix(drag,held&&clickAge>.15&&(!quiet||toy)?reach:0,dt,.045);
  spinSpeed*=Math.Exp(-dt*8);
  spin+=(dx+dy*.76)*4.6+spinSpeed*dt;
  double highSpeed=ease((rollSpeed-175)/390);
  double near=(1-ease((gap-41)/10))*ease((distance-13)/10)*(1-ease((Math.Abs(ballY-13)-15)/12));
  double contact=toy&&free?near*(1-highSpeed)*(1-action):0;
  ballHold=mix(ballHold,contact,dt,contact>ballHold?.072:.045);
  ballPress=mix(ballPress,held?contact:0,dt,.056);
  cuddle=mix(cuddle,ballHold*(held?1:ease((rest-3.35)/1.1)),dt,.085);
  playLean=mix(playLean,ballHold*(.25+.6*pat+.15*Math.Sin(age*2.52)),dt,.07);
  approach=mix(approach,rest>.12&&rest<1.2?1:0,dt,.09);
 }
 public void Wheel(int delta){rest=0;if(activity<=0)rollTarget+=Math.Sign(delta)*pi*2;else if(Math.Abs(rollTarget-roll)<pi*.85)rollTarget+=Math.Sign(delta)*pi*2;activity=.18;}
 class Foot {
  public double x,y,sx,sy,h,t=1,tx,ty,peak,duration,downTime,angle,prevPhase;
  public bool set,air;
 }
 double groundX,groundY,cadence;
 // Footfall timing and the body's stride share a phase, but once a paw lifts
 // it lands on its own clock, even if the mouse stops or reverses.
 void Step(Foot f,int j,Joint socket,double dt,double speed){
  double hx=x+scale*socket.x,hy=y+scale*(23+.52*socket.z);
  double lag=j==0?0:j==1?.5:j==2?.54:.04;
  double phaseNow=travelBeat+lag+runMix*(j==1?-.413:j==3?.43:0);
  double fraction=phaseNow-Math.Floor(phaseNow);
  if(!f.set){
   f.set=true;f.x=hx;f.y=hy;f.air=false;f.h=f.angle=0;
   f.prevPhase=fraction;f.downTime=.09;
  }
  bool beat=fraction<f.prevPhase-.5;
  f.prevPhase=fraction;
  double rx=(hx-f.x)/scale,rz=(hy-f.y)/scale/.52;
  double err=len(rx,rz);
  double forward=(rx*groundX+rz*groundY/.52)/Math.Max(1,speed);
  double drive=ease((speed-25)/150);
  bool slow=speed<26;
  bool running=runMix>.4;
  double duration=1/Math.Max(1,cadence);
  double stance=C((21+runMix*16)/Math.Max(1,speed),.034,.26);
  if(!f.air){
   f.downTime+=dt;
   bool other=feet[j^1].air;
   bool late=err>18.5+runMix*4.5||forward>15+runMix*6;
   bool locked=running&&speed>225&&Math.Abs(turnSpeed)<3.2;
   bool start=beat&&speed>28;
   bool adjust=err>(slow?2.5:10.5)&&!other&&f.downTime>.048;
   if(locked){adjust=false;late=forward>16+runMix*2||err>22;}
   if((late||start||adjust)&&(f.downTime>.018||err>23)){
    f.sx=f.x;f.sy=f.y;f.air=true;f.t=0;
    f.duration=C(duration-stance,.126,.224);
    if(!locked)f.duration=C(.207-.046*drive+runMix*.009,.125,.227);
    else if(!beat){
     double window=duration*(1-fraction);
     if(window<.126)window+=duration;
     f.duration=C(window-stance*.87,.118,.235);
    }
    if(slow)f.duration=.144;
    if(err>16&&!locked)f.duration*=.86;
    f.peak=slow?C(2+err*.25,2.4,5):4.1+drive*2.4+runMix*2.6;
   }
  }
  if(f.air){
   f.t=Math.Min(1,f.t+dt/f.duration);
   double u=f.t,remaining=(1-u)*f.duration;
   double lead=remaining+stance*.51;
   double aheadX=groundX*lead,aheadY=groundY*lead;
   double prediction=Math.Min(1,(12+runMix*6+remaining*550)/Math.Max(.1,len(aheadX,aheadY/.52)));
   double tx=hx+scale*aheadX*prediction,ty=hy+scale*aheadY*prediction;
   if(u<=dt/f.duration+.000001){f.tx=tx;f.ty=ty;}
   double track=1-ease((u-.6)/.4);
   f.tx=mix(f.tx,tx,dt*track,.023);f.ty=mix(f.ty,ty,dt*track,.023);
   double q=ease(u);
   f.x=f.sx+(f.tx-f.sx)*q;f.y=f.sy+(f.ty-f.sy)*q;
   double arc=4*u*(1-u);
   f.h=f.peak*arc*arc*(1.14-.28*u);
   f.angle=arc*(24-39*u);
   if(u>=1){f.air=false;f.downTime=0;f.h=f.angle=0;}
  }
  // A soft reach limit handles a teleport or a very fast flick.
  double a=(f.x-hx)/scale,b=(f.y-hy)/scale/.52,span=len(a,b);
  double limit=16+runMix*5;
  if(span>limit&&(f.air||span>limit+8)){
   double bound=limit+5*Math.Tanh((span-limit)/5);
   f.x=hx+scale*a*bound/span;f.y=hy+scale*.52*b*bound/span;
  }
 }
 Foot[] feet={new Foot(),new Foot(),new Foot(),new Foot()};
 public void Tick(double dt,double mx,double my,Rectangle bounds,bool held){
  age+=dt;clickAge+=dt;rest+=dt;activity-=dt;shaking-=dt;stun-=dt;
  if(age>blinkAt+.16)blinkAt=age+1.8+random.NextDouble()*3;
  if(!initialized){ready=false;lastX=restX=mx;lastY=restY=my;rest=0;}
  double dx=(mx-lastX)/scale,dy=(my-lastY)/scale;
  lastX=mx;lastY=my;
  if(!initialized){trailX=anchorX=mx;trailY=anchorY=my;settled=0;planted=quiet;asleep=false;filteredSpeed=0;travel=0;}
  double offset=len(mx-anchorX,my-anchorY);
  if(quiet&&nap>.5&&rest>4.5)asleep=true;
  double wake=quiet?(nap>.35?5:sit>.4?3.5:2.5):3*scale;
  Pose(dt,dx,dy,held);
  if(engaged||len(mx-restX,my-restY)>wake||held){rest=0;restX=mx;restY=my;}
  if(quiet){
   if(planted&&(offset>(asleep?26:9)||held||(wantTap>0&&!waitingForTap))){planted=false;asleep=false;settled=0;}
   if(!planted){
    settled=len(dx,dy)/dt<18?settled+dt:0;
    if(settled>.16){planted=true;anchorX=mx;anchorY=my;settled=0;}
   }
  }else planted=false;
  sightX=mix(sightX,planted?C((mx-anchorX)/10,-1,1):0,dt,.065);
  sightY=mix(sightY,planted?C((my-anchorY)/10,-1,1):0,dt,.065);
  if(!quiet&&!engaged&&Math.Abs(dx)>2 && Math.Abs(dx)/dt>950 && stun<-.5){
   if(sign!=Math.Sign(dx)){turn=shaking>0?turn+1:1;sign=Math.Sign(dx);shaking=.24;if(turn>=5){stun=1.15;turn=0;}}
  }
  // Approach the ball from the current side. Cross over only when it passes the body.
  double cx=planted?anchorX:mx,cy=planted?anchorY:my;
  if(quiet&&!planted&&!held){
   double gap=len(mx-trailX,my-trailY);
   double slack=5.5*(1-ease((gap-11)/18))*(1-ease(settled/.15));
   double f=Math.Max(0,1-slack/Math.Max(.01,gap));
   cx=trailX+(mx-trailX)*f;cy=trailY+(my-trailY)*f;
  }
  trailX=cx;trailY=cy;
  double rel=(cx-x)/scale;
  travel=planted?0:dx*side<0?travel+Math.Abs(dx):Math.Max(0,travel-Math.Abs(dx)*2);
  if(rest>.12)travel=0;
  if(!initialized||cx>bounds.Right-70*scale){side=1;travel=0;}
  if(cx<bounds.Left+70*scale){side=-1;travel=0;}
  else if(!(toy&&held)&&!engaged&&action<.18&&cx<bounds.Right-70*scale&&initialized&&((dx*side<0&&rel*side < -6)||travel>(quiet?62:38))){side=-side;travel=0;}
  aim=initialized?mix(aim,side,dt,.059):side;
  double radius=toy?38-2*drag:41-7*drag-(quiet?0:3*nap);
  double gx=C(cx-aim*radius*scale,bounds.Left+32*scale,bounds.Right-32*scale);
  double gy=C(cy-(17+7*(1-Math.Abs(aim)))*scale,bounds.Top+36*scale,bounds.Bottom-32*scale);
  // Keep the body on the same trajectory while the two paws take over.
  if(engaged||action>.002){
   double targetX=mode==Gesture.Horizontal?31:mode==Gesture.Text?34:mode==Gesture.Move?32:35;
   double targetY=mode==Gesture.Horizontal?3:mode==Gesture.Drag?2:mode==Gesture.Text?7:6;
   holdX=mix(holdX==0?targetX:holdX,targetX-pressure,dt,.08);
   holdY=mix(holdY==0?targetY:holdY,targetY,dt,.08);
   double goalX=C(mx-aim*holdX*scale,bounds.Left+29*scale,bounds.Right-29*scale);
   double goalY=C(my-holdY*scale,bounds.Top+34*scale,bounds.Bottom-30*scale);
   gx+=(goalX-gx)*action;gy+=(goalY-gy)*action;
   if(initialized){
    double carry=ease((action-.12)/.86);
    x+=C(dx*scale*carry,-23,23);y+=C(dy*scale*carry,-23,23);
   }
   if(engaged){planted=false;asleep=false;travel=0;settled=0;}
  }
  if(!initialized||len(gx-x,gy-y)>900*scale){initialized=true;x=gx;y=gy;vx=vy=0;foreach(Foot f in feet)f.set=false;}
  // Analytic critically damped spring in screen space.
  if(toy&&held&&!engaged&&initialized){double follow=ease(pressure)*.8;x+=C(dx*scale*follow,-18,18);y+=C(dy*scale*follow,-18,18);}
  double ox=x,oy=y,w=36+action*10+pressure*7,k=Math.Exp(-w*dt);
  double ax=x-gx,ay=y-gy,bx=vx+w*ax,by=vy+w*ay;
  x=gx+(ax+bx*dt)*k;y=gy+(ay+by*dt)*k;vx=(vx-w*bx*dt)*k;vy=(vy-w*by*dt)*k;
  double ux=(x-ox)/scale/dt,uy=(y-oy)/scale/dt,speed=len(ux,uy);
  filteredSpeed=mix(filteredSpeed,speed,dt,.045);
  if(quiet)speed=filteredSpeed;
  speed*=1-.78*action;

  pace=mix(pace,ease((speed-10)/80),dt,speed>45?.04:.09);

  double dir=ux/(speed+1),up=uy/(speed+1);
  double heading=speed>90?dir:aim*(.45+(quiet?0:.15*approach))*(1-nap);
  face=mix(face,heading+(shoulder*(.37+pressure*.05)-heading)*action,dt,.099);
  depth=mix(depth,speed>28?up*(1-action):0,dt,.09);
  look=mix(look,C((mx-x)/scale/70+sightX*.7,-1,1),dt,.067);
  tilt=mix(tilt,C((my-y)/scale/75,-1,1),dt,.075);
  lean=mix(lean,planted?0:C((dx/dt-ux)/2400,-1,1),dt,.055);
  sit=mix(sit,engaged?.45:rest>1.05?1:0,dt,rest>1?.19:.055);
  nap=mix(nap,rest>4.55?1:0,dt,rest>4.55?.28:.075);
  if(engaged){
   ballHold=mix(ballHold,0,dt,.038);cuddle=mix(cuddle,0,dt,.05);playLean=mix(playLean,0,dt,.05);
   ballPress=mix(ballPress,0,dt,.04);hitAge+=dt;
   ballX=(mx-x)/scale;ballY=(my-y)/scale;
   pat=mix(pat,0,dt,.07);drag=mix(drag,0,dt,.07);
  }else{
   Toy(dt,mx,my,held,dx,dy,speed);
  }
  double distToPointer=len(ballX,ballY);
  gripWeight=mix(gripWeight,1-ease((distToPointer-43)/26),dt,.056);
  stretchArm=action*gripWeight*(1-nap);
  for(int index=0;index<2;index++){
   int which=index==0?-1:1;
   double hand=1-oneHand*ease((1-which*shoulder)*.5);
   double weight=stretchArm*hand;
   double targetX=ballX-shoulder*gripX+which*across*handGap;
   double targetY=ballY+gripY+which*along*handGap+pull*1.1;
   bool nearPaw=which==(ballX<0?-1:1);
   double attention=nearPaw?ballHold:Math.Max(cuddle,ballHold*pat*.36);
   if(!engaged&&toy&&attention>.001){
    double windup=Math.Sin(pi*ease(catchTimer/.115));
    double angle=nearPaw?-.15-.50*cuddle-.22*pat+.15*Math.Sin(age*2.2):.81;
    double radiusAtPaw=15.65-2.2*pat+2.4*windup;
    targetX=ballX-(ballX<0?-1:1)*radiusAtPaw*Math.Cos(angle);
    targetY=ballY+radiusAtPaw*Math.Sin(angle)-3*windup;
    weight=Math.Max(weight,attention);
   }
   if(engaged||toy&&attention>.001){
    double response=reachMix[index]<.02?.015:.038;
    reachX[index]=mix(reachX[index],C(targetX,-39,39),dt,response);
    reachY[index]=mix(reachY[index],C(targetY,-19,29),dt,response);
   }
   reachMix[index]=mix(reachMix[index],weight,dt,.029);
  }
  tilt=mix(tilt,C(ballY/48+sightY*.6,-1,1),dt,.035);
  if(activity<=0)rollTarget=Math.Round(rollTarget/(2*pi))*2*pi;
  roll+=C((rollTarget-roll)*(1-Math.Exp(-dt/.075)),-dt*16,dt*16);
  if(activity<=0&&Math.Abs(rollTarget-roll)<.003)roll=rollTarget=0;
  flip=mix(flip,stun>0?1:0,dt,.11);
  Animate(dt,ux,uy,speed,dx,dy);
 }
 static Color rgb(int hex){return Color.FromArgb(255,Color.FromArgb(hex));}
 Color ink=rgb(0x39232a),dark=rgb(0x512f31),rust=rgb(0xba4323),red=rgb(0xe8622c),light=rgb(0xff883a),ivory=rgb(0xfff4d8),white=rgb(0xfffdf5),black=rgb(0x251d28);
 Graphics g;
 void dot(Color c,double x,double y,double a,double b){using(var brush=new SolidBrush(c))g.FillEllipse(brush,(float)(x-a),(float)(y-b),(float)(2*a),(float)(2*b));}
 void oval(Color c,double x,double y,double a,double b,double degrees){
  var save=g.Save();g.TranslateTransform((float)x,(float)y);g.RotateTransform((float)degrees);dot(c,0,0,a,b);g.Restore(save);
 }
 void line(Color c,double w,params double[] pts){
  using(var pen=new Pen(c,(float)w)){pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
   PointF[] p=new PointF[pts.Length/2];for(int j=0;j<p.Length;j++)p[j]=new PointF((float)pts[2*j],(float)pts[2*j+1]);
   if(p.Length==2)g.DrawLine(pen,p[0],p[1]);else g.DrawCurve(pen,p);
  }
 }
 void shape(Color c,params double[] pts){
  PointF[] p=new PointF[pts.Length/2];for(int j=0;j<p.Length;j++)p[j]=new PointF((float)pts[2*j],(float)pts[2*j+1]);
  using(var b=new SolidBrush(c))g.FillClosedCurve(b,p,FillMode.Winding,.49f);
 }
 // Coordinates in the ground plane, with height projected separately.
 struct Joint {
  public double x,z,h;
  public Joint(double X,double Z,double H){x=X;z=Z;h=H;}
  public double Y {get{return 23+z*.52-h;}}
  public Joint Offset(double angle,double forward,double right,double lift){
   double s=Math.Sin(angle),c=Math.Cos(angle);
   return new Joint(x+forward*s+right*c,z+forward*c-right*s,h+lift);
  }
 }
 Joint chest,hip,skull;
 Joint[] anchors=new Joint[4];
 double lastStepTime,eyeLag,yaw,neck,haunch,headAngle,bend,brake,breath,ears,travelBeat,runMix,move,turnSpeed,previousSpeed,landing,lookBias;
 double[] links=new double[13];
 bool ready;
 static double Short(double a){return Math.Atan2(Math.Sin(a),Math.Cos(a));}
 static double Follow(double current,double target,double dt,double lag,double cap){
  double delta=Short(target-current);
  return current+C(delta*(1-Math.Exp(-dt/lag)),-cap*dt,cap*dt);
 }
 void Animate(double dt,double ux,double uy,double speed,double dx,double dy){
  double ground=len(ux,uy/.52),fast=ease((ground-22)/100)*(1-action);
  double focus=side*.29+sightX*.23+.045*Math.Sin(age*1.43);
  double desired=Math.Atan2(ux,uy/.52);
  double tracking=toy&&!engaged?(1-ease((len(ballX,ballY-12)-44)/24))*(1-nap):0;
  double ballHeading=Math.Atan2(ballX,Math.Max(6,ballY/.52+7));
  if(tracking>.001){
   desired+=Short(ballHeading-desired)*tracking;
   focus+=Short(ballHeading-focus)*.38*tracking;
   fast*=1-.8*ballPress;
  }
  if(engaged&&action>.6)lastStepTime=age-.5;
  if(fast>.32)lastStepTime=age;
  double glanceTime=age%6.4;
  double peek=Math.Sin(pi*C((glanceTime-2.1)/.78,0,1))*(1-action)*(1-nap)*(1-move)*(1-ballHold);
  eyeLag=mix(eyeLag,peek,dt,.065);
  if(!ready){
   yaw=neck=haunch=headAngle=focus;
   for(int j=0;j<links.Length;j++)links[j]=focus+.65;
   ready=true;
  }
  double was=yaw;
  if(fast>.08)yaw=Follow(yaw,desired,dt,.055,15);
  else if(age-lastStepTime>.49||action>.2||tracking>.55)yaw=Follow(yaw,focus*(1-nap),dt,.18,5.1);
  turnSpeed=mix(turnSpeed,Short(yaw-was)/dt,dt,.065);
  neck=Follow(neck,yaw+turnSpeed*.017,dt,.038,17);
  haunch=Follow(haunch,yaw,dt,.086,13);
  bend=Short(neck-haunch);
  double gaze=Math.Atan2(ballX+dx*.045/dt,(ballY+dy*.045/dt)/.52+8);
  double extra=C(Short(gaze-neck),-.72,.72);
  double glance=(.23+.32*tracking+.77*fast+.56*ease((age-lastStepTime-.14)/.26)*(1-move))*(1-nap)*(1-action);
  headAngle=Follow(headAngle,neck+glance*extra-.37*eyeLag*side+.14*sightX+.11*action*shoulder,dt,.042,20);
  double vel=Math.Min(1050,ground);
  brake=mix(brake,C((previousSpeed-vel)/400,-1,1),dt,.035);
  previousSpeed=mix(previousSpeed,vel,dt,.10);
  move=mix(move,fast,dt,fast>move?.05:.105);
  runMix=mix(runMix,ease((ground-156)/173)*(1-action),dt,.117);
  // At flick speeds cap stride, never the mouse or root position. Translate
  // every active step in the same reference frame to avoid a snapped leg.
  double ratio=ground>470?(470+100*Math.Tanh((ground-470)/100))/ground:1;
  double excessX=ux*(1-ratio)*dt*scale,excessY=uy*(1-ratio)*dt*scale;
  if(ratio<1)foreach(Foot f in feet){
   f.x+=excessX;f.y+=excessY;f.sx+=excessX;f.sy+=excessY;f.tx+=excessX;f.ty+=excessY;
  }
  groundX=mix(groundX,ux*ratio,dt,.028);
  groundY=mix(groundY,uy*ratio,dt,.028);
  double footSpeed=len(groundX,groundY/.52);
  double rate=footSpeed/(40+runMix*88);
  cadence=mix(cadence,Math.Min(4.5,rate),dt,.056);
  travelBeat+=cadence*dt*(1-action);
  phase=2*pi*travelBeat;
  double swing=Math.Sin(phase),bounce=Math.Cos(2*phase+.5);
  breath=Math.Sin(age*(nap>.5?2.3:3.15))*(.64+.4*nap)*(1-move);
  double trot=move*(1-runMix);
  double push=runMix*Math.Cos(phase-3.26);
  landing=mix(landing,Math.Max(0,brake)*4,dt,.047);
  double baseH=19+breath*.65+trot*bounce*1.45+runMix*(1+2.25*Math.Sin(phase-.25)-1.6*Math.Cos(2*phase+1.7))-landing;
  double drift=1.6*trot*swing+2*C(bend,-1,1);
  Joint axis=new Joint(0,0,baseH);
  double reach=13+3.8*push-4*sit-3*nap;
  chest=axis.Offset(neck,reach+brake*2.6,drift,-1.6*push+sit*1.7-nap*10);
  hip=axis.Offset(haunch,-reach,-drift*.68,1.15+1.8*push-7.2*sit-3*nap);
  skull=chest.Offset(headAngle,6+brake*1.8-4*action,1.1*sightX,16.1-4*move-2.3*runMix+breath*.45+2*action-6*nap+pat*2+1.1*Math.Sin(phase-.55)*move);
  skull.x+=sightX*1.9+lean*1.5+pat*side*3-shoulder*action*3.2;
  skull.x+=playLean*side*.6+cuddle*side*.8;
  skull.h-=playLean*1.45+ballHold*.5;
  skull.h+=ballPress*5.5;skull.x-=ballPress*side*2.5;
  skull.h+=1.1*(1-Math.Cos(headAngle))-sightY*2;
  lookBias=mix(lookBias,C(extra*1.5+sightX-side*peek*1.3,-1,1),dt,.029);
  double twitch=age%4.83;
  ears=mix(ears,brake*13+push*9+Math.Sin(phase-.6)*move*6+(twitch<.25?12*Math.Sin(twitch*8*pi):0),dt,.036);
  for(int j=0;j<13;j++){
   double u=j/12.0;
   double target=j==0?haunch+(.97+Math.Sin(age*1.24)*.2)*(1-move)*(1-nap)*shoulder+1.19*nap*shoulder:links[j-1];
   links[j]=Follow(links[j],target,dt,.019+.005*u,17);
  }
  for(int j=0;j<4;j++){
   bool front=j<2;int lr=(j&1)==0?-1:1;
   double dir=front?neck:haunch;
   Joint a=(front?chest:hip).Offset(dir,0,lr*8.2,lr*(front?1:-1)*swing*trot*1.5-3);
   anchors[j]=a;
   Step(feet[j],j,a,dt,footSpeed);
  }
 }
 void Spine(bool edge){
  double pad=edge?1.7:0;
  Color baseColor=edge?white:ink;
  line(baseColor,28+2*pad,hip.x,hip.Y,chest.x,chest.Y);
  dot(baseColor,hip.x,hip.Y,15.5+pad,15+pad);
  dot(baseColor,chest.x,chest.Y,14.6+pad,14.2+pad);
  if(edge)return;
  double middle=(hip.Y+chest.Y)*.5-4-2.5*runMix*Math.Cos(phase);
  line(red,22,hip.x,hip.Y-3,(hip.x+chest.x)*.5,middle,chest.x,chest.Y-3);
  dot(red,hip.x,hip.Y-2,15,13.3);
  dot(red,chest.x,chest.Y-3,13.9,11.6);
 }
 void Tail(bool edge){
  Joint end=hip.Offset(haunch,-7,0,2);
  for(int j=0;j<=32;j++){
   double u=j/32.0;
   double angle=links[(int)(u*12)]+.24*Math.Sin(age*2.6-3*u)*u+.12*move*Math.Sin(phase-3*u);
   double elevation=(-.11+u*1.16+.26*Math.Sin(age*2.15-2*u)+.21*move*Math.Sin(phase-4*u)-move*.31)*(1-nap)-nap*.16;
   if(j!=0)end=end.Offset(angle,-1.48*Math.Cos(elevation),0,1.48*Math.Sin(elevation));
   double radius=6.1+4.25*Math.Sin(pi*u*.89);
   dot(edge?white:((j/5)%2==0?rust:light),end.x,end.Y,radius+(edge?1.8:0),radius+(edge?1.8:0));
  }
 }
 void Skull(bool edge){
  double s=Math.Sin(headAngle),c=Math.Cos(headAngle);
  var state=g.Save();
  g.TranslateTransform((float)skull.x,(float)skull.Y);
  g.RotateTransform((float)(nap*19+pat*paw*7+flip*Math.Sin(age*19)*9+turnSpeed*.47+sightX*4+brake*5*s));
  double size=.88+.1*(1-move)+.025*sit;
  g.ScaleTransform((float)size,(float)(size*(1-.12*nap-.06*landing/4)));
  for(int sideEar=-1;sideEar<=1;sideEar+=2){
   double earX=sideEar*15.3*c-s*9,earY=-13-3*s*sideEar;
   var save=g.Save();g.TranslateTransform((float)earX,(float)earY);
   g.ScaleTransform((float)(sideEar*(.8+.2*Math.Abs(c))),1);
   g.RotateTransform((float)(9+ears*(sideEar==1?1:.65)+nap*34+move*13));
   if(edge)dot(white,1,-2,11,12);
   else{
    shape(ink,-9,-3,2,-13,9,-12,10,1,6,8,-5,6);
    shape(c>-.2?ivory:rust,-8,-2,2,-11,8,-11,8,1,5,6,-5,6);
    shape(dark,-5,0,4,-8,6,-6,5,3,0,6);
   }
   g.Restore(save);
  }
  dot(edge?white:ink,0,0,edge?27:25,edge?22:20.6);
  if(!edge)dot(red,0,-.3,24,19.4);
  for(int j=-1;j<=1;j+=2){
   double sideView=Math.Cos(headAngle+j*.81);
   if(sideView<-.46)continue;
   double cheekX=19*Math.Sin(headAngle+j*.98),cheekY=5.7-3.6*j*s;
   double cheek=ease((sideView+.46)/.4);
   dot(edge?white:red,cheekX,cheekY,(edge?9:7.3)*cheek,(edge?10:8.1)*cheek);
   if(!edge&&sideView>-.1)oval(ivory,cheekX,cheekY,4.1*ease((sideView+.1)/.36),7.9,j*42+s*17);
  }
  double blink=age<blinkAt?0:Math.Sin(pi*C((age-blinkAt)/.16,0,1));
  double open=(1-nap)*(1-blink);
  if(!edge){
   for(int j=-1;j<=1;j+=2){
    double a=headAngle+j*.45,vis=ease((Math.Cos(a)+.12)/.43);
    if(vis<.01)continue;
    double ex=22*Math.Sin(a),ey=2.6+ballHold*1.65+tilt*1.6-3.4*s*j-3*(1-c);
    oval(ivory,ex*.95,ey-8.4,4.7*vis,2.4,j*17+s*11);
    ex+=lookBias*.9;
    if(open<.18)line(ivory,1.9,ex-3*vis,ey,ex,ey+1.15,ex+3*vis,ey);
    else if(flip>.5)line(ink,1.8,ex-j*2,ey-2,ex+j*2,ey,ex-j*2,ey+2);
    else{
     dot(rgb(0xffcb76),ex,ey,3.25*vis,3.95*open);
     dot(black,ex+.68*vis*lookBias,ey,1.48*vis,2.22*open);
    }
   }
  }
  double profile=ease((c+.4)/.53);
  if(profile>.01){
   double nx=20*s,ny=10+ballHold*1.3+tilt*2-6*(1-c);
   dot(edge?white:ivory,nx,ny,(edge?10:8)*profile,(edge?8:6.2)*profile);
   if(!edge){
    dot(black,nx+3*s,ny-2.5,3.65*profile,2.45*profile);
    if(pat>.43)dot(rgb(0xe68778),nx,ny+3,2,1.6);
   }
  }
  g.Restore(state);
 }
 void Rig(bool edge){
  bool back=Math.Cos(yaw)<-.25;
  int nearRear=Math.Sin(haunch)>0?2:3,nearFront=Math.Sin(neck)>0?0:1;
  if(!back)Tail(edge);
  bool first=reachMix[nearFront^1]>.4||drag>.35||pat>.15&&paw==((nearFront^1)*2-1);
  bool second=reachMix[nearFront]>.4||drag>.35||pat>.15&&paw==(nearFront*2-1);
  Leg(nearRear^1,0,edge);if(!first)Leg(nearFront^1,0,edge);
  if(back)Skull(edge);
  Spine(edge);
  Leg(nearRear,0,edge);
  if(!second)Leg(nearFront,0,edge);
  if(!back)Skull(edge);
  if(back)Tail(edge);
  if(first)Leg(nearFront^1,0,edge);if(second)Leg(nearFront,0,edge);
 }

 void Leg(int j,double bob,bool edge){
  int lr=j%2==0?-1:1,fore=j<2?1:-1;
  Joint a=anchors[j];double sx=a.x,sy=a.Y;
  Foot foot=feet[j];double fx=(foot.x-x)/scale,fy=(foot.y-y)/scale-foot.h;
  double p=fore<0||toy?0:Math.Max(drag,lr==paw?Math.Min(1,pat*1.6):pat*.37);
  double tx=ballX-12*paw,ty=ballY-4-6*Math.Sin(pi*pat);
  if(drag>.1){tx=ballX-paw*9;ty=ballY+lr*8;}
  double stretch=Math.Max(1,len(tx-sx,ty-sy)/24);
  fx+=(sx+(tx-sx)/stretch-fx)*p;fy+=(sy+(ty-sy)/stretch-fy)*p;
  fx+=(lr*12+face*9-fx)*nap;fy+=(22-fy)*nap;
  double grip=fore>0?reachMix[j]:0;
  if(grip>.001){
   double ax=reachX[j],ay=reachY[j];
   sx+=grip*(shoulder*13-sx);sy+=grip*(10-sy);
   double reach=len(ax-sx,ay-sy);
   double limit=Math.Max(1,reach/26);
   fx+=(sx+(ax-sx)/limit-fx)*grip;
   fy+=(sy+(ay-sy)/limit-fy)*grip;
  }
  double r=fore<0?5.45:4.96;
  double near=-lr*Math.Sin(fore>0?neck:haunch);
  Color c=edge?white:(near<-.24?rgb(flat?0x42312d:0x673834):fore>0?ink:dark);
  if(grip>.001)line(c,2*r+(edge?4-grip:0),sx,sy,sx+(fx-sx)*(.5+.18*grip),sy+(fy-sy)*(.5-.1*grip)+grip*(2+lr),fx,fy);
  else{
   double direction=fore>0?neck:haunch;
   double strideSide=Math.Sin(direction);
   double curl=C(foot.h/8,0,1);
   double ankleX=fx-strideSide*(2.45+1.65*curl);
   double ankleY=fy-(2.45+.85*curl);
   double dx=ankleX-sx,dz=(fy-sy+foot.h-a.h)/.52,dh=foot.h+2.45-a.h;
   double len2=dx*dx+dz*dz+dh*dh;
   double u=Math.Sin(direction)*(-fore),v=Math.Cos(direction)*(-fore);
   double k=(u*dx+v*dz)/Math.Max(.01,len2);
   double bx=u-k*dx,bz=v-k*dz,bh=-k*dh;
   double bendLength=Math.Sqrt(5+9*Math.Log(1+Math.Exp((106-len2*.25)/9)))/Math.Max(.35,Math.Sqrt(bx*bx+bz*bz+bh*bh));
   double kneeX=(sx+ankleX)*.5+bx*bendLength,kneeY=(sy+ankleY)*.5+(.52*bz-bh)*bendLength;
   double pad=edge?3.4:0;
   line(c,r*1.54+pad,sx,sy,kneeX,kneeY,ankleX,ankleY,fx,fy);
   line(c,r*2.04+pad,sx,sy,kneeX,kneeY);
  }
  double pawTilt=foot.angle*Math.Sin(yaw)*(1-grip);
  oval(c,fx,fy,r+1.15+(edge?1.6:0),r-1.1+(edge?1.7:0),pawTilt);
  if(!edge&&grip>.35){
   int fade=(int)(255*ease((grip-.35)/.55));
   dot(Color.FromArgb(fade,rgb(0x875944)),fx,fy,4.7,4.5);
   for(int q=-1;q<=1;q++)dot(Color.FromArgb(fade,ivory),fx+shoulder*2.65,fy+q*2.4,1.04,.85);
  }
  if(!edge&&p>.45){dot(rgb(0xed9c83),fx,fy+1,2.4,1.9);for(int i=-1;i<=1;i++)dot(ivory,fx+i*2.6,fy-2.3,.9,1);}
 }
 public void DrawBall(Graphics gr,double ballX,double ballY,double size){
  g=gr;var origin=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
  g.TranslateTransform((float)ballX,(float)ballY);g.ScaleTransform((float)size,(float)size);ballX=ballY=0;
  {

   var toy=g.Save();
   g.TranslateTransform((float)ballX,(float)ballY);
   double squash=(hitAge<.29?.18*Math.Cos(hitAge*35)*Math.Exp(-hitAge*10):0)+ballPress*.075;
   g.ScaleTransform((float)(1-squash),(float)(1+squash));
   g.RotateTransform((float)(spin%360));
   Color fur=rgb(flat?0x533b34:0xe8622c),stripe=rgb(flat?0x98644a:0xff883a);
   Color yarnLight=rgb(flat?0xe5c69e:0xfff4d8),rim=rgb(flat?0x241f22:0x39232a);
   dot(rgb(flat?0xe9e2d6:0xfffdf5),0,0,13.4,13.4);dot(rim,0,0,11.9,11.9);
   dot(fur,0,0,10.6,10.6);
   line(stripe,2.5,-9,2,-5,-3,1,-7,5,-8);
   line(yarnLight,1.4,-7,5,-3,0,2,-3,8,-5);
   line(stripe,1.6,-5,8,1,3,8,0);
   line(yarnLight,1.25,0,9,5,6,9,2);
   line(stripe,1.65,-8,-4,-6,-7,-3,-9);
   g.Restore(toy);
   if(hitAge<.26)for(int i=0;i<3;i++){
    double a=i*1.05-2.6,u=hitAge/.26,r=14+u*9;
    line(Color.FromArgb((int)(255*(1-u)),179,116,70),2.5,ballX+r*Math.Cos(a),ballY+r*Math.Sin(a),ballX+(r+5)*Math.Cos(a),ballY+(r+5)*Math.Sin(a));
   }
  }
  dot(rgb(0xfff4d8),0,0,3.35,3.35);dot(rgb(0x241f22),0,0,1.7,1.7);g.Restore(origin);
 }
 public void Paint(Graphics gr,double px,double py,double size){
  ink=rgb(flat?0x241f22:0x39232a);dark=rgb(flat?0x332b2b:0x512f31);
  red=rgb(flat?0x533b34:0xe8622c);light=rgb(flat?0x98644a:0xff883a);
  rust=rgb(flat?0x382925:0xba4323);ivory=rgb(flat?0xe5c69e:0xfff4d8);
  white=rgb(flat?0xe9e2d6:0xfffdf5);
  g=gr;var original=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
  g.TranslateTransform((float)px,(float)py);g.ScaleTransform((float)size,(float)size);
  if(!ready)Animate(.01,0,0,0,0,0);
  dot(Color.FromArgb((int)(39-10*runMix),36,19,25),0,26,20+12*Math.Abs(Math.Sin(yaw)),4+4*Math.Abs(Math.Cos(yaw)));
  var upright=g.Save();
  g.RotateTransform((float)(roll*180/pi+flip*66));
  Rig(true);Rig(false);
  g.Restore(upright);
  if(sample&&!engaged){if(toy)DrawBall(gr,ballX,ballY,1);else{dot(Color.White,ballX,ballY,5.5,5.5);dot(black,ballX,ballY,3.6,3.6);}}
  if(nap>.45&&!quiet){
   using(var font=new Font("Arial",11,FontStyle.Bold,GraphicsUnit.Pixel))
   for(int j=0;j<2;j++){
    double u=(age*.58+j*.5)%1;float a=(float)(20+u*9),b=(float)(-22-u*16);
    g.DrawString("z",font,Brushes.White,a+1,b+1);g.DrawString("z",font,Brushes.SaddleBrown,a,b);
   }
  }
  g.Restore(original);
 }
}
class PetWindow:Form{
 [StructLayout(LayoutKind.Sequential)]struct Blend{public byte op,flags,alpha,format;}
 [StructLayout(LayoutKind.Sequential)]struct Header{public int size,width,height;public ushort planes,bits;public int type,bytes,x,y,used,important;}
 [StructLayout(LayoutKind.Sequential)]struct Device{public ushort page,usage;public int flags;public IntPtr target;}
 [DllImport("user32")]static extern bool RegisterRawInputDevices(Device[] dev,uint n,uint bytes);
 [DllImport("user32")]static extern uint GetRawInputData(IntPtr input,uint command,IntPtr data,ref uint size,uint header);
 [DllImport("user32")]static extern bool GetCursorPos(out Point p);
 [DllImport("user32")]static extern short GetAsyncKeyState(int k);
 [DllImport("user32")]static extern bool UpdateLayeredWindow(IntPtr w,IntPtr dc,ref Point pos,ref Size size,IntPtr src,ref Point origin,int key,ref Blend b,uint flags);
 [DllImport("user32")]static extern bool SetProcessDpiAwarenessContext(IntPtr value);
 [DllImport("user32")]static extern bool SetProcessDPIAware();
 [DllImport("user32")]static extern bool PeekMessage(out NativeMsg msg,IntPtr hwnd,uint min,uint max,uint remove);
 [StructLayout(LayoutKind.Sequential)]struct NativeMsg{public IntPtr h;public uint code;public IntPtr w,l;public uint time;public Point p;public uint extra;}
 [DllImport("gdi32")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32")]static extern bool DeleteDC(IntPtr dc);
 [DllImport("gdi32")]static extern bool DeleteObject(IntPtr obj);
 [DllImport("gdi32")]static extern IntPtr CreateDIBSection(IntPtr dc,ref Header h,uint usage,out IntPtr bits,IntPtr section,uint offset);
 [DllImport("winmm")]static extern int timeBeginPeriod(int n);
 [DllImport("winmm")]static extern int timeEndPeriod(int n);
 [DllImport("user32")]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
 [DllImport("user32")]static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32")]static extern bool DestroyIcon(IntPtr icon);
 [DllImport("dwmapi")]static extern int DwmFlush();
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x8|0x80000|0x20|0x80|0x08000000;return p;}}
 Panda pet=new Panda{scale=.72};NotifyIcon tray;ContextMenuStrip menu;bool wheel,paused,left,right,perf,quitting,hot;
 IntPtr dc,dib,old,raw;Bitmap bmp;Graphics g;int width=288;Rectangle bounds;Point prev;
 Stopwatch clock=Stopwatch.StartNew();double last,deadline;int frames,errors;double total,maxCost;
 List<double> intervals=new List<double>();
 ToolStripMenuItem pause;
 EventWaitHandle cursorOn;
 Process helper;
 void StartCursor(){
  if(perf)return;
  int pid=Process.GetCurrentProcess().Id;
  cursorOn=new EventWaitHandle(true,EventResetMode.ManualReset,"ChestnutTip"+pid);
  helper=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--tip "+pid){UseShellExecute=false,CreateNoWindow=true});
 }
 sealed class Yarn:Form {
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x8|0x80000|0x20|0x80|0x08000000;return p;}}
  IntPtr dc,dib,old;Bitmap image;Graphics brush;
  public Yarn(){
   FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;Location=new Point(-150,-150);
   Size=new Size(96,96);Header hd=new Header{size=40,width=96,height=-96,planes=1,bits=32};
   dc=CreateCompatibleDC(IntPtr.Zero);IntPtr bits;dib=CreateDIBSection(dc,ref hd,0,out bits,IntPtr.Zero,0);
   old=SelectObject(dc,dib);image=new Bitmap(96,96,384,PixelFormat.Format32bppPArgb,bits);brush=Graphics.FromImage(image);
  }
  public bool Draw(Panda pet,Point mouse){
   brush.Clear(Color.Transparent);pet.DrawBall(brush,48,48,pet.scale);brush.Flush();
   var pos=new Point(mouse.X-48,mouse.Y-48);Point zero=Point.Empty;
   Size sz=new Size(96,96);Blend blend=new Blend{alpha=255,format=1};
   return UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref sz,dc,ref zero,0,ref blend,2);
  }
  protected override void Dispose(bool disposing){
   if(disposing&&dc!=IntPtr.Zero){brush.Dispose();image.Dispose();SelectObject(dc,old);DeleteObject(dib);DeleteDC(dc);dc=IntPtr.Zero;}
   base.Dispose(disposing);
  }
 }
 [DllImport("user32")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint flags);
 [DllImport("user32")]static extern int GetWindowLong(IntPtr h,int index);
 Yarn yarn=new Yarn();
 [StructLayout(LayoutKind.Sequential)]struct CursorInfo{public int size,flags;public IntPtr cursor;public Point point;}
 [DllImport("user32")]static extern bool GetCursorInfo(ref CursorInfo c);
 [DllImport("user32")]static extern IntPtr LoadCursor(IntPtr h,IntPtr name);
 [DllImport("user32")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [StructLayout(LayoutKind.Sequential)]struct Gui {public int size,flags;public IntPtr active,focus,capture,menu,move,caret;public Rectangle rect;}
 [DllImport("user32")]static extern bool GetGUIThreadInfo(uint id,ref Gui info);
 public static bool Editor(string name){
  switch(name.ToLowerInvariant()){
   case "capcut":case "jianyingpro":case "jianying":case "adobe premiere pro":case "afterfx":case "resolve":case "vegas":case "filmora":case "wondershare filmora":case "davinci resolve":return true;
   default:return false;
  }
 }
 IntPtr prevWindow;bool editor,editing,manual,auto=true,helperOff,dimmed,dragging,precisionHot;
 Point pressed;double lastCheck,quietUntil,heldAt;byte visibility=255;
 ToolStripMenuItem precision;
 void Inspect(double t){
  if(t-lastCheck<.055)return;
  lastCheck=t;
  IntPtr w=GetForegroundWindow();uint pid;
  uint thread=GetWindowThreadProcessId(w,out pid);
  if(w!=prevWindow){
   prevWindow=w;editor=false;
   try{using(var proc=Process.GetProcessById((int)pid))editor=Editor(proc.ProcessName);}catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  }
  Gui state=new Gui{size=Marshal.SizeOf(typeof(Gui))};
  editing=thread!=0&&GetGUIThreadInfo(thread,ref state)&&state.caret!=IntPtr.Zero;
 }
 static readonly int[] ids={32512,32513,32644,32645,32642,32643,32646,32649,32515,32514,32650,32516,32651,32648};
 static readonly Gesture[] gestures={Gesture.Free,Gesture.Text,Gesture.Horizontal,Gesture.Vertical,Gesture.DownSlope,Gesture.UpSlope,Gesture.Move,Gesture.Link,Gesture.Point,Gesture.Busy,Gesture.Busy,Gesture.Text,Gesture.Point,Gesture.Point};
 [DllImport("user32")] static extern bool DrawIconEx(IntPtr h,int x,int y,IntPtr icon,int w,int height,int step,IntPtr brush,uint flags);
 static int[] Mask(IntPtr icon,Color bg){
  using(var bmp=new Bitmap(40,40,PixelFormat.Format32bppRgb)){
   using(var g=Graphics.FromImage(bmp)){
    g.Clear(bg);var dc=g.GetHdc();
    try{DrawIconEx(dc,0,0,icon,40,40,0,IntPtr.Zero,3);}finally{g.ReleaseHdc(dc);}
   }
   var data=bmp.LockBits(new Rectangle(0,0,40,40),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
   int[] pixels=new int[1600];Marshal.Copy(data.Scan0,pixels,0,1600);bmp.UnlockBits(data);return pixels;
  }
 }
 static Gesture Infer(IntPtr icon,bool editingApp){
  int[] black=Mask(icon,Color.Black),white=Mask(icon,Color.White);
  double n=0,x=0,y=0,xx=0,xy=0,yy=0;int[] cols=new int[40],rows=new int[40];
  for(int i=0;i<1600;i++){
   if(((black[i]&0xf0f0f0)==0)&&((white[i]&0xf0f0f0)==0xf0f0f0))continue;
   int a=i%40,b=i/40;n++;x+=a;y+=b;xx+=a*a;xy+=a*b;yy+=b*b;cols[a]++;rows[b]++;
  }
  if(n>9){
   xx-=x*x/n;yy-=y*y/n;xy-=x*y/n;
   if(Math.Abs(xy)>.66*Math.Sqrt(xx*yy))return xy>0?Gesture.DownSlope:Gesture.UpSlope;
   int col=0,row=0;for(int i=0;i<40;i++){col=Math.Max(col,cols[i]);row=Math.Max(row,rows[i]);}
   if(xx>yy*2.3||row>col*1.8)return Gesture.Horizontal;
   if(yy>xx*2.3||col>row*1.8)return editingApp?Gesture.Trim:Gesture.Text;
   if(row>19&&col>19)return Gesture.Move;
  }
  return editingApp?Gesture.Trim:Gesture.Point;
 }
 public static Gesture Classify(IntPtr cursor,bool app){
  for(int i=0;i<ids.Length;i++)if(cursor==LoadCursor(IntPtr.Zero,new IntPtr(ids[i])))return gestures[i];
  if(cursor==Cursors.Hand.Handle)return Gesture.Link;
  return Infer(cursor,app);
 }
 IntPtr known;Gesture current;bool knownApp;double lastShape;
 Gesture ReadShape(double t){
  var info=new CursorInfo{size=Marshal.SizeOf(typeof(CursorInfo))};
  if(!GetCursorInfo(ref info)||info.flags!=1||info.cursor==IntPtr.Zero)return editing||current==Gesture.Text?Gesture.Text:Gesture.Free;
  if(known!=info.cursor||knownApp!=editor||t-lastShape>.4){
   known=info.cursor;knownApp=editor;lastShape=t;
   current=Classify(known,editor);
   if(current==Gesture.Text){
    int h=Cursors.IBeam.Size.Height;
    pet.halfSpan=Math.Max(6,h*.28);
   }
  }
  return current;
 }
 public static Gesture Choose(Gesture shape,bool app,bool caret,bool moving,bool toy){
  if(shape!=Gesture.Free)return shape;
  if(moving&&(app||!toy))return Gesture.Drag;
  if((app||caret)&&!toy)return Gesture.Point;
  return Gesture.Free;
 }
 public PetWindow(bool test){
  perf=test;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;Size=new Size(width,width);StartPosition=FormStartPosition.Manual;Location=new Point(-300,-300);
  Header hd=new Header{size=40,width=width,height=-width,planes=1,bits=32};
  dc=CreateCompatibleDC(IntPtr.Zero);IntPtr data;dib=CreateDIBSection(dc,ref hd,0,out data,IntPtr.Zero,0);
  old=SelectObject(dc,dib);bmp=new Bitmap(width,width,width*4,PixelFormat.Format32bppPArgb,data);g=Graphics.FromImage(bmp);
  raw=Marshal.AllocHGlobal(256);
  Device[] dev={new Device{page=1,usage=2,flags=256,target=Handle}};
  wheel=RegisterRawInputDevices(dev,1,(uint)Marshal.SizeOf(typeof(Device)));
  if(test)pet.toy=true;
  hot=RegisterHotKey(Handle,1,0x4003,0x79);
  menu=new ContextMenuStrip();menu.Items.Add("栗子  ·  小熊猫").Enabled=false;
  pause=new ToolStripMenuItem(hot?"暂停跟随    Ctrl+Alt+F10":"暂停跟随");pause.Click+=delegate{Toggle();};menu.Items.Add(pause);
  precisionHot=RegisterHotKey(Handle,2,0x4003,0x78);
  precision=new ToolStripMenuItem(precisionHot?"精细操作    Ctrl+Alt+F9":"精细操作"){CheckOnClick=true};
  precision.CheckedChanged+=delegate{manual=precision.Checked;};menu.Items.Add(precision);
  var smart=new ToolStripMenuItem("跟随光标变换动作"){CheckOnClick=true,Checked=true};
  smart.CheckedChanged+=delegate{auto=smart.Checked;};menu.Items.Add(smart);
  var simple=new ToolStripMenuItem("深栗色简约外观"){CheckOnClick=true,Checked=true};
  simple.CheckedChanged+=delegate{pet.flat=simple.Checked;};menu.Items.Add(simple);
  var calm=new ToolStripMenuItem("轻动作 · 滚动时不翻身"){CheckOnClick=true,Checked=true};
  calm.CheckedChanged+=delegate{pet.quiet=calm.Checked;pet.initialized=false;};menu.Items.Add(calm);
  foreach(double size in new double[]{.60,.72,.86,1,1.28,1.6}){
   var item=new ToolStripMenuItem("大小  "+Math.Round(size*100)+"%"){Checked=size==pet.scale,Tag=size};
   item.Click+=delegate{foreach(ToolStripItem it in menu.Items)if(it.Tag is double)((ToolStripMenuItem)it).Checked=it==item;pet.scale=size;pet.initialized=false;};
   menu.Items.Add(item);
  }
  menu.Items.Add(new ToolStripSeparator());menu.Items.Add("退出",null,delegate{Close();});
  Icon ico;
  using(var iconImage=new Bitmap(64,64))using(var ig=Graphics.FromImage(iconImage)){
   Panda p=new Panda();p.Tick(.016,300,300,new Rectangle(0,0,900,900),false);p.Paint(ig,32,42,1.04);
   IntPtr h=iconImage.GetHicon();ico=(Icon)Icon.FromHandle(h).Clone();DestroyIcon(h);
  }
  tray=new NotifyIcon{Icon=ico,Visible=true,Text="栗子 · 小熊猫 | 右键设置，双击暂停",ContextMenuStrip=menu};tray.DoubleClick+=delegate{Toggle();};
  if(test)Console.WriteLine("Wheel "+wheel+" Hotkey "+hot);
  StartCursor();
  var tips=new ToolStripMenuItem("指针样式");menu.Items.Insert(2,tips);
  foreach(string style in new[]{"毛线球","小圆点","原系统指针"}){
   var opt=new ToolStripMenuItem(style){Checked=style=="毛线球"};
   opt.Click+=delegate{foreach(ToolStripMenuItem other in tips.DropDownItems)other.Checked=other==opt;
    pet.toy=style=="毛线球";custom=style!="原系统指针";RefreshCursor();};
   tips.DropDownItems.Add(opt);
  }
  timeBeginPeriod(1);Application.Idle+=Idle;
 }
 bool custom=true;
 void RefreshCursor(){if(paused||!custom||!pet.toy||helperOff)yarn.Hide();if(cursorOn!=null){if(custom&&!paused&&!helperOff)cursorOn.Set();else cursorOn.Reset();}}
 void Toggle(){paused=!paused;RefreshCursor();Visible=!paused;dimmed=false;pause.Checked=paused;pause.Text=(paused?"继续跟随":"暂停跟随")+(hot?"    Ctrl+Alt+F10":"");pet.initialized=false;}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
  if(m.Msg==0x312&&m.WParam.ToInt32()==1)Toggle();
  if(m.Msg==0x312&&m.WParam.ToInt32()==2&&precision!=null)precision.Checked=!precision.Checked;
  if(m.Msg==0xff&&!paused&&raw!=IntPtr.Zero){
   uint size=256,head=(uint)(8+2*IntPtr.Size);
   uint result=GetRawInputData(m.LParam,0x10000003,raw,ref size,head);
   if(result<=256&&result>=head+8&&Marshal.ReadInt32(raw)==0&&(Marshal.ReadInt16(raw,(int)head+4)&1024)!=0){if(pet.quiet||pet.mode!=Gesture.Free)quietUntil=clock.Elapsed.TotalSeconds+.24;else pet.Wheel(Marshal.ReadInt16(raw,(int)head+6));}
  }
  base.WndProc(ref m);
 }
 void Idle(object sender,EventArgs args){
  NativeMsg msg;
  while(!quitting&&!PeekMessage(out msg,IntPtr.Zero,0,0,0)){
   if(paused){Thread.Sleep(25);continue;}
   double t=clock.Elapsed.TotalSeconds;
   if(t<deadline){Point latest;if(perf||!GetCursorPos(out latest)||(latest==prev&&left==(GetAsyncKeyState(1)<0)&&right==(GetAsyncKeyState(2)<0))){Thread.Sleep(1);continue;}}
   Point mouse;if(!GetCursorPos(out mouse)){Thread.Sleep(50);continue;}
   if(perf){double path=t<1?t:Math.Floor(t)+Math.Max(0,(t%1-.4)/.6);mouse=new Point(600+(int)(200*Math.Sin(path*3)),460+(int)(70*Math.Sin(path*5)));if(frames==60)pet.Click(1);}
   if(!bounds.Contains(mouse))bounds=Screen.FromPoint(mouse).Bounds;
   bool l=GetAsyncKeyState(1)<0,r=GetAsyncKeyState(2)<0;
   if(!perf)Inspect(t);
   Gesture shape=perf?Gesture.Free:ReadShape(t);
   if(l&&!left){pressed=mouse;heldAt=t;}
   if(!l)dragging=false;
   else if(Math.Abs(mouse.X-pressed.X)>4||Math.Abs(mouse.Y-pressed.Y)>4||t-heldAt>.22)dragging=true;
   Gesture pose=auto?Choose(shape,editor,editing,dragging,pet.toy):Gesture.Free;
   if(perf)pose=t<1?Gesture.Free:t<2?Gesture.Text:t<3?Gesture.Horizontal:t<4?Gesture.Vertical:Gesture.Move;
   pet.SetMode(pose);
   bool native=manual||(auto&&(pose==Gesture.Drag||(!pet.toy&&(editor||editing))));
   if(helperOff!=native){helperOff=native;RefreshCursor();}
   int alpha=manual?0:t<quietUntil?185:229;
   if(alpha==0)visibility=0;
   else visibility=(byte)Math.Min(alpha,visibility+21);
   if(alpha>70&&pose==Gesture.Free&&pet.mode==Gesture.Free){if(l&&!left)pet.Click(-1);if(r&&!right)pet.Click(1);}
   if(visibility==0&&!perf){
    if(!dimmed){var hideAt=new Point(-30000,-30000);var noSrc=Point.Empty;var area=new Size(width,width);var hideBlend=new Blend{alpha=0,format=1};UpdateLayeredWindow(Handle,IntPtr.Zero,ref hideAt,ref area,dc,ref noSrc,0,ref hideBlend,2);dimmed=true;pet.initialized=false;pet.pat=pet.drag=pet.roll=pet.rollTarget=0;}
    if(yarn.Visible)yarn.Hide();
    left=l;right=r;prev=mouse;last=t;Thread.Sleep(12);continue;
   }
   if(dimmed){dimmed=false;TopMost=true;}
   left=l;right=r;
   if(perf&&frames>10)intervals.Add((t-last)*1000);
   double dt=Panda.C(t-last,.001,.05);last=t;
   int n=(int)Math.Ceiling(dt/.012);
   for(int j=1;j<=n;j++)pet.Tick(dt/n,pet.initialized?prev.X+(mouse.X-prev.X)*j/(double)n:mouse.X,pet.initialized?prev.Y+(mouse.Y-prev.Y)*j/(double)n:mouse.Y,bounds,l);
   prev=mouse;
   Point pos=new Point((int)Math.Round(pet.x)-width/2,(int)Math.Round(pet.y)-width/2),zero=Point.Empty;
   Size sz=new Size(width,width);Blend blend=new Blend{alpha=perf?(byte)255:visibility,format=1};
   g.Clear(Color.Transparent);pet.Paint(g,pet.x-pos.X,pet.y-pos.Y,pet.scale);g.Flush();
   if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref sz,dc,ref zero,0,ref blend,2))errors++;
   if((GetWindowLong(Handle,-20)&8)==0)SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,19);
   if(custom&&pet.toy&&shape==Gesture.Free&&pose==Gesture.Free&&!helperOff){
    if(!yarn.Visible)yarn.Show();
    if(!yarn.Draw(pet,mouse))errors++;
   }else if(yarn.Visible)yarn.Hide();
   double cost=clock.Elapsed.TotalSeconds-t;total+=cost;maxCost=Math.Max(maxCost,cost);frames++;
   if(perf&&t>=5){
    intervals.Sort();File.WriteAllText("timing.txt",String.Format("frames {0}, seconds {1:F3}, mean draw {2:F3} ms, max {3:F3} ms, p50 interval {4:F2} ms, p95 {5:F2} ms, failed {6}, hotkey {7}, wheel {8}, visible {9}",frames,t,total*1000/frames,maxCost*1000,intervals[intervals.Count/2],intervals[intervals.Count*95/100],errors,hot,wheel,Visible));Close();return;
   }
   if(pose!=pet.mode){deadline=t+.004;if(DwmFlush()!=0)deadline=t+.008;}
   else if(pet.rest>6)deadline=t+.039;
   else if(pet.rest>4)deadline=t+.022;
   else {deadline=t+.004;if(DwmFlush()!=0)deadline=t+.008;}
  }
 }
 protected override void OnFormClosed(FormClosedEventArgs e){
  quitting=true;yarn.Dispose();if(cursorOn!=null){cursorOn.Reset();cursorOn.Dispose();helper.Dispose();}Application.Idle-=Idle;timeEndPeriod(1);UnregisterHotKey(Handle,1);UnregisterHotKey(Handle,2);tray.Visible=false;tray.Icon.Dispose();tray.Dispose();menu.Dispose();
  g.Dispose();bmp.Dispose();SelectObject(dc,old);DeleteObject(dib);DeleteDC(dc);Marshal.FreeHGlobal(raw);raw=IntPtr.Zero;
  base.OnFormClosed(e);
 }
 static void Preview(){
  using(var im=new Bitmap(128,128))using(var gr=Graphics.FromImage(im))using(var buf=new MemoryStream()){
    Panda p=new Panda();p.Tick(.01,500,500,new Rectangle(0,0,1000,1000),false);p.Paint(gr,64,83,2.06);
    im.Save(buf,ImageFormat.Png);
    using(var f=new BinaryWriter(File.Create("Chestnut.ico"))){
     f.Write(new byte[]{0,0,1,0,1,0,128,128,0,0,1,0,32,0});f.Write((int)buf.Length);f.Write(22);f.Write(buf.ToArray());
    }
  }
  using(var canvas=new Bitmap(1330,360,PixelFormat.Format24bppRgb))using(var g=Graphics.FromImage(canvas)){
   g.Clear(Color.FromArgb(245,242,234));
   Cursor[] cs={Cursors.IBeam,Cursors.SizeWE,Cursors.SizeNS,Cursors.SizeNWSE,Cursors.SizeAll};
   string[] titles={"抱住工字光标","左右拉伸","上下推拉","斜向缩放","双爪搬移"};
   using(var font=new Font("Microsoft YaHei",17,FontStyle.Bold,GraphicsUnit.Pixel))
   for(int i=0;i<5;i++){
    if(i==0)using(var bg=new SolidBrush(Color.FromArgb(204,212,209)))g.FillRectangle(bg,0,0,276,282);
    var p=new Panda{scale=.72};p.SetMode(Classify(cs[i].Handle,false));p.halfSpan=Cursors.IBeam.Size.Height*.28;
    for(int j=0;j<110;j++)p.Tick(.01,600,400,new Rectangle(0,0,1920,1080),i>0);
    for(int row=0;row<2;row++){
     int zoom=row==0?3:1;
     int ax=160+255*i+(int)(p.ballX*.36*zoom),ay=row==0?115:251;
     p.Paint(g,ax-p.ballX*.72*zoom,ay-p.ballY*.72*zoom,.72*zoom);
     var cursor=cs[i];Point h=cursor.HotSpot;
     var dc=g.GetHdc();try{DrawIconEx(dc,ax-h.X*zoom,ay-h.Y*zoom,cursor.Handle,cursor.Size.Width*zoom,cursor.Size.Height*zoom,0,IntPtr.Zero,3);}finally{g.ReleaseHdc(dc);}
    }
    var label=titles[i];g.DrawString(label,font,Brushes.SaddleBrown,160+255*i-g.MeasureString(label,font).Width/2,305);
   }
   canvas.Save("Gestures.png",ImageFormat.Png);
  }
  using(var pic=new Bitmap(1200,420))using(var gg=Graphics.FromImage(pic)){
   gg.Clear(Color.FromArgb(243,240,231));
   for(int i=0;i<5;i++){
    var p=new Panda{sample=true};for(int j=0;j<=(i==4?690:i==0?75:95);j++){
     if(i==3&&j==83)p.Click(-1);
     p.Tick(.01,1200+(i==1?5:i==2?-4:0)*j,400,new Rectangle(0,0,2400,1000),false);
    }
    p.Paint(gg,(i==2?150:105)+i*240,134,1.48);p.Paint(gg,(i==2?150:105)+i*240,313,.72);
   }pic.Save("Preview.png",ImageFormat.Png);
  }
 }
 [STAThread]static void Main(string[] args){
  try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{SetProcessDPIAware();}
  if(args.Length>0&&args[0]=="--preview"){Preview();return;}
  if(args.Length==2&&args[0]=="--tip"){Tip.Run(int.Parse(args[1]));return;}
  bool first;using(var mutex=new Mutex(true,"Local\\ChestnutPandaCursor_v1",out first)){
   if(!first)return;
   Application.EnableVisualStyles();Application.Run(new PetWindow(args.Length>0&&args[0]=="--test"));
  }
 }
}











