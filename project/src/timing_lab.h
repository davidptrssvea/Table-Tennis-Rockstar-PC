#pragma once
#include <atomic>
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <cstdint>
#include <algorithm>
namespace ttl {
// Only enabled by the offline dynamic match clock. Keep slow-motion warp
// in the original calculations by normalizing against the unwarped delta.
inline std::atomic<float> stepRatio{0.f};
inline bool balanced(){return stepRatio.load(std::memory_order_relaxed)>0.f;}
inline double pictureScale(){
 const float ratio=stepRatio.load(std::memory_order_relaxed);
 return ratio>0.f?ratio:1.f;
}
inline std::atomic<int> cap{60};
inline std::atomic<unsigned long long> swaps{0};
inline std::atomic<uint16_t> pad{0};
inline std::atomic<bool> snap{false};
inline bool qa(){static const bool flag=std::getenv("TT_LAB_PAD")!=nullptr;return flag;}
inline std::atomic<int> selection{60};
inline std::atomic<long long> updated{0};
// The pause movie runs at 60 Hz. The match timer stops when the game pauses,
// leaving its last delta frozen. Give the UI a complete tick even on entry:
// its first script creates the lists that OnEnter immediately localizes.
inline double pauseFrame(double original){
 if(!balanced() && cap.load(std::memory_order_relaxed)==60)return original;
 return double(1.f/60.f);
}
inline void poll(long long now){
 static long long next=0;
 if(now<next)return;
 next=now+40000000;
 FILE* f=std::fopen("timing.txt","r");
 if(!f)return;
 int c=0,m=0,key=0,shot=0;
 const int n=std::fscanf(f,"%d %d %d %d",&c,&m,&key,&shot);
 std::fclose(f);
 if(n<2 || (c!=30 && c!=45 && c!=50 && c!=60 && c!=90 && c!=120) || (m<0 || m>2))return;
 selection.store(c+256*m);
 if(qa()){
   pad=uint16_t(key);
   static int last=0;
   if(shot && shot!=last){snap=true;last=shot;}
 }
}
struct StepClock {
 long long last=0;
 double debt=0;
 float next(long long now,int fps){
   double t=(now-last)*1e-9;last=now;
   if(t>0.1 || t<=0){debt=0;t=1.0/fps;}
   // Limit long frames to the physics range. Pay back a short stall over later updates.
   const double dt=std::clamp(t+debt,1.0/240,1.0/30);
   debt=std::clamp(t+debt-dt,-0.005,0.033333333);
   return static_cast<float>(dt);
 }
};
}
