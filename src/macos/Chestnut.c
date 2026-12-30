#include <dlfcn.h>
#include <math.h>
#include <stdio.h>
#include <time.h>
typedef void *ID;
typedef struct { double x,y; } Point;
typedef struct { Point origin,size; } Rect;
static ID (*cls)(const char*),(*sel)(const char*);
static ID msg,app,pet,ball,pv,bv,images[304],target,status;
static double x,y,lx,ly,last,quiet,phase,spin,pat,turn,dist,elapsed;
static int side=1,wasMoving,paused,down,ready;
#define CALL(type,...) ((type(*)(ID,ID,##__VA_ARGS__))msg)
#define M(obj,s) CALL(ID)(obj,sel(s))
#define A(obj,s,a) CALL(ID,ID)(obj,sel(s),a)
#define V(obj,s,a) CALL(void,ID)(obj,sel(s),a)
#define I(obj,s,a) CALL(void,long)(obj,sel(s),a)
#define B(obj,s,a) CALL(void,signed char)(obj,sel(s),a)
#define NEW(name) M(cls(name),"alloc")
static ID str(const char *s){return CALL(ID,const char*)(cls("NSString"),sel("stringWithUTF8String:"),s);}
static ID overlay(double n,ID *view){
 Rect r={{0,0},{n,n}};
 ID w=CALL(ID,Rect,unsigned long,unsigned long,signed char)(NEW("NSWindow"),sel("initWithContentRect:styleMask:backing:defer:"),r,0,2,0);
 B(w,"setOpaque:",0);B(w,"setHasShadow:",0);B(w,"setIgnoresMouseEvents:",1);
 V(w,"setBackgroundColor:",M(cls("NSColor"),"clearColor")); I(w,"setLevel:",25);I(w,"setCollectionBehavior:",1|16|256);
 *view=CALL(ID,Rect)(NEW("NSImageView"),sel("initWithFrame:"),r);
 I(*view,"setImageScaling:",1);V(w,"setContentView:",*view);return w;
}
static void place(ID w,ID view,int frame,double px,double py){
 V(view,"setImage:",images[frame]);
 CALL(void,Point)(w,sel("setFrameOrigin:"),(Point){round(px),round(py)});
}
static void toggle(ID self,ID cmd,ID item){
 paused=!paused;ready=0;
 V(item,"setTitle:",str(paused?"继续跟随":"暂停跟随"));
 if(paused){V(pet,"orderOut:",0);V(ball,"orderOut:",0);}
}
static void tick(ID self,ID cmd,ID timer){
 if(paused)return;
 ID pool=M(NEW("NSAutoreleasePool"),"init");
 Point m=CALL(Point)(cls("NSEvent"),sel("mouseLocation"));
 int held=CALL(unsigned long)(cls("NSEvent"),sel("pressedMouseButtons"))&3;
 struct timespec ts;clock_gettime(CLOCK_MONOTONIC,&ts);
 double now=ts.tv_sec+ts.tv_nsec*1e-9,dt=fmin(.05,fmax(.001,now-last));last=now;elapsed+=dt;
 if(!ready){lx=m.x;ly=m.y;x=lx-41;y=ly+17;turn=1;side=1;pat=1;}
 double dx=m.x-lx,dy=m.y-ly,d=hypot(dx,dy);
 lx=m.x;ly=m.y;quiet=d>.3||held?0:quiet+dt;
 dist=dx*side<0?dist+fabs(dx):fmax(0,dist-fabs(dx)*2);
 if(dist>35){side=-side;dist=0;}
 ID screens=M(cls("NSScreen"),"screens");
 unsigned long count=CALL(unsigned long)(screens,sel("count"));
 for(unsigned long i=0;i<count;i++){
  ID screen=CALL(ID,unsigned long)(screens,sel("objectAtIndex:"),i);Rect r;
#ifdef __x86_64__
  ((void(*)(Rect*,ID,ID))dlsym(RTLD_DEFAULT,"objc_msgSend_stret"))(&r,screen,sel("frame"));
#else
  r=CALL(Rect)(screen,sel("frame"));
#endif
  double a=m.x-r.origin.x,b=m.y-r.origin.y;
  if(a<0||b<0||a>=r.size.x||b>=r.size.y)continue;
  if(a<65)side=-1;if(a>r.size.x-65)side=1;
  turn+=(side-turn)*(1-exp(-dt/.075));
  double gx=m.x-turn*(held?34:41),gy=fmin(m.y+17,r.origin.y+r.size.y-39);
  double k=1-exp(-dt/(held?.025:.048)),sx=(gx-x)*k,sy=(gy-y)*k;
  x+=sx;y+=sy;
  double step=hypot(sx,sy),speed=step/dt;
  phase+=fmin(step/62,dt*6.2);spin+=(dx-dy)/73;
  pat+=dt;
  if(speed>85)wasMoving=1;
  if((held&&!down)||(wasMoving&&speed<45&&hypot(x-m.x,y-m.y)<48)){pat=0;wasMoving=0;}
  down=held;
  int frame=(int)(fmod(elapsed,3)*12);
  if(quiet>5)frame=92+(int)(fmod(elapsed,2)*14);
  else if(held&&pat>.17)frame=120+(int)((phase-floor(phase))*24);
  else if(pat<.36){frame=68+(int)(pat/.36*24);spin+=dt*2.5;}
  else if(speed>22)frame=36+(int)((phase-floor(phase))*32);
  if(turn<0)frame+=160;
  place(pet,pv,frame,x-64,y-64);
  place(ball,bv,144+(int)((spin-floor(spin))*16),m.x-16,m.y-16);
  if(!ready){CALL(void)(pet,sel("orderFrontRegardless"));CALL(void)(ball,sel("orderFrontRegardless"));ready=1;}
  break;
 }
 CALL(void)(pool,sel("drain"));
}
int main(void){
 if(!dlopen("/System/Library/Frameworks/AppKit.framework/AppKit",RTLD_NOW|RTLD_GLOBAL))return 1;
 cls=dlsym(RTLD_DEFAULT,"objc_getClass");sel=dlsym(RTLD_DEFAULT,"sel_registerName");msg=dlsym(RTLD_DEFAULT,"objc_msgSend");
 if(!cls||!sel||!msg)return 2;
 ID pool=M(NEW("NSAutoreleasePool"),"init");
 app=M(cls("NSApplication"),"sharedApplication");CALL(signed char,long)(app,sel("setActivationPolicy:"),1);
 ID (*make)(ID,const char*,unsigned long)=dlsym(RTLD_DEFAULT,"objc_allocateClassPair");
 signed char (*add)(ID,ID,void*,const char*)=dlsym(RTLD_DEFAULT,"class_addMethod");
 void (*reg)(ID)=dlsym(RTLD_DEFAULT,"objc_registerClassPair");
 ID type=make(cls("NSObject"),"ChestnutActions",0);
 add(type,sel("tick:"),tick,"v@:@");add(type,sel("toggle:"),toggle,"v@:@");reg(type);
 target=M(M(type,"alloc"),"init");
 ID root=M(M(cls("NSBundle"),"mainBundle"),"resourcePath");
 for(int i=0;i<304;i++){
  char file[40];snprintf(file,sizeof file,"Art/%d.png",i);
  images[i]=A(NEW("NSImage"),"initWithContentsOfFile:",A(root,"stringByAppendingPathComponent:",str(file)));
  if(!images[i])return 3;
 }
 status=CALL(ID,double)(M(cls("NSStatusBar"),"systemStatusBar"),sel("statusItemWithLength:"),-1.0);
 M(status,"retain");V(M(status,"button"),"setTitle:",str("栗子"));
 ID menu=A(NEW("NSMenu"),"initWithTitle:",str("栗子"));
 ID item=CALL(ID,ID,ID,ID)(menu,sel("addItemWithTitle:action:keyEquivalent:"),str("暂停跟随"),sel("toggle:"),str(""));
 V(item,"setTarget:",target);
 item=CALL(ID,ID,ID,ID)(menu,sel("addItemWithTitle:action:keyEquivalent:"),str("退出栗子"),sel("terminate:"),str("q"));
 V(item,"setTarget:",app);V(status,"setMenu:",menu);
 pet=overlay(128,&pv);ball=overlay(32,&bv);
 ID timer=CALL(ID,double,ID,ID,ID,signed char)(cls("NSTimer"),sel("timerWithTimeInterval:target:selector:userInfo:repeats:"),1.0/90,target,sel("tick:"),0,1);
 CALL(void,ID,ID)(M(cls("NSRunLoop"),"mainRunLoop"),sel("addTimer:forMode:"),timer,*(ID*)dlsym(RTLD_DEFAULT,"NSRunLoopCommonModes"));
 CALL(void)(app,sel("run"));CALL(void)(pool,sel("drain"));return 0;
}

