use super::SensorFrame;
use std::f32::consts::TAU;

#[derive(Default)]
pub struct Scout {
    phase: f32,
    rotation: f32,
    probe_leg: usize,
    probe_age: f32,
    probe_yaw: [f32; 2],
    lifted: bool,
    pace: f32,
    elapsed: f32,
    heading: f32,
    target: f32,
    mode: i32,
    visits: [f32; 12],
    last_range: i32,
    novelty: f32,
    cooldown: f32,
    close: f32,
    bias: f32,
}

const STANCE:f32=0.31;
const WALK:i32=1;
const LOOK:i32=2;
const TURN:i32=3;
const AVOID:i32=4;

impl Scout {
    fn change(&mut self, mode:i32) {
        self.mode=mode;
        self.elapsed=0.;
    }

    pub fn tick(&mut self, scan:SensorFrame, muscles:[f32;8], dt:f32)->([f32;8],[f32;8],i32) {
        self.heading+=scan.gyro[1]*dt;
        self.elapsed+=dt;
        self.cooldown-=dt;
        let supported=scan.contacts.count_ones()>=3 && scan.acceleration[1]>3.;
        let range=scan.range_mm;
        if self.last_range>0 && range>0 && scan.gyro[1].abs()<0.3 {
            self.novelty=(self.novelty+(range-self.last_range).abs() as f32/100.).min(1.);
        }
        if range>0 && self.last_range==0 { self.novelty=1.; }
        self.last_range=range;
        self.novelty*=(-dt/0.8).exp();
        if (1..145).contains(&range) {self.close+=dt;} else {self.close=0.;}
        let sector=((self.heading*12./TAU).round() as i32).rem_euclid(12) as usize;
        for score in &mut self.visits { *score*=(-dt/36.).exp(); }
        self.visits[sector]+=dt;
        let side=if self.visits[(sector+1)%12] <= self.visits[(sector+11)%12] {1.} else {-1.};
        let arousal=muscles.iter().sum::<f32>()/8.;
        if self.close>0.09 && self.mode!=AVOID {
            self.target=self.heading+side*1.18;
            self.change(AVOID);
        }
        match self.mode {
            0 if self.elapsed>0.65 && supported => {self.target=self.heading;self.change(WALK);}
            WALK if self.elapsed>6.8 || (self.cooldown<=0. && self.novelty>0.55) => {
                // Settle, then probe with the leg on the intended turn side.
                self.probe_leg = usize::from(side > 0.);
                self.probe_age = 0.;
                self.lifted = false;
                self.change(LOOK);
                self.cooldown=4.;
            }
            LOOK => {
                let free = scan.contacts & (1 << self.probe_leg) == 0;
                if self.elapsed > 0.36 && supported && scan.contacts.count_ones() >= 5 {
                    self.probe_age += dt;
                    if self.probe_age > 0.16 && free { self.lifted = true; }
                }
                let landed = self.lifted && !free && self.probe_age > 0.82;
                if landed || self.elapsed > 2.1 {
                    let direction = if self.probe_leg == 1 {1.} else {-1.};
                    self.target = self.heading + direction*(0.39+0.16*arousal);
                    self.change(TURN);
                }
            }
            TURN|AVOID if (self.target-self.heading).abs()<0.085 || self.elapsed>14. => {
                if self.close>0. {
                    self.target=self.heading+(self.target-self.heading).signum()*0.9;
                    self.elapsed=0.;
                } else { self.target=self.heading; self.change(WALK); }
            }
            _=>()
        }
        let turning=matches!(self.mode,TURN|AVOID);
        let walking=self.mode==WALK;
        let moving=supported && (walking||turning);
        // Stop cycling when support is lost. Keep the legs preloaded.
        let target = if moving { 1. } else { 0. };
        self.pace += (target-self.pace).clamp(-4.*dt,4.*dt);
        let error = self.target-self.heading;
        self.bias += (error.clamp(-0.25,0.25)-self.bias)*(1.-(-dt/0.3).exp());
        let steering = if turning {error.signum()} else {(self.bias*1.2).clamp(-0.3,0.3)};
        self.rotation += (steering-self.rotation).clamp(-2.5*dt,2.5*dt);
        let speed = if turning {1.25} else {0.73+arousal*0.05};
        if moving { self.phase=(self.phase+dt*speed).fract(); }

        // Stagger contralateral support. Sweep forward only on the raised arc.
        const OFFSET: [f32;4] = [0.,0.375,0.75,0.125];
        const STRIDE: [f32;4] = [0.068, 0.103, 0.10, 0.070];
        const SUPPORT: [f32;4] = [STANCE;4];
        const RELEASE: [f32;4] = [-0.1, -0.06, -0.25, -0.32];
        let mut pulls = [STANCE;8];
        let mut yaw = [0.;8];
        for i in 0..8 {
            let pair = i/2;
            let side = if i%2==0 {1.} else {-1.};
            let phase = (self.phase+OFFSET[pair]+if i%2==0 {0.} else {0.5}).fract();
            let width = 0.235;
            let swing = (phase.min(width-phase)*12.0).clamp(0.,1.);
            let airborne = scan.contacts & (1<<i)==0;
            let target = SUPPORT[pair]+swing*(RELEASE[pair]-SUPPORT[pair]);
            pulls[i] += self.pace*(target-STANCE);
            let progress=if phase<width {phase/width} else {(1.-phase)/(1.-width)};
            let reach=-(0.5*TAU*progress).cos();
            let walk=side*STRIDE[pair]*reach;
            let turn=0.14*reach;
            yaw[i] = self.pace*(walk*(1.-self.rotation.abs()) + turn*self.rotation);
            if pair == 0 {
                // A front foot must clear the ground before reaching. Keep its
                // azimuth through touchdown and blend into the next stance.
                let probe = self.mode == LOOK && self.probe_leg == i && supported
                    && scan.contacts.count_ones() >= 5;
                if probe {
                    let t = self.probe_age;
                    let lift = (t/0.38).min((1.13-t)/0.54).clamp(0.,1.);
                    pulls[i] = STANCE-0.82*lift*lift*(3.-2.*lift);
                    if self.lifted && airborne && t < 0.93 {
                        self.probe_yaw[i] = (self.probe_yaw[i]+dt*0.62).min(0.19);
                    }
                } else {
                    self.probe_yaw[i] = (self.probe_yaw[i]-dt*0.30).max(0.);
                }
                yaw[i] = (yaw[i] + side*self.probe_yaw[i]).clamp(-0.26,0.26);
            }
        }
        (pulls,yaw,self.mode)
    }
}

#[test]
fn support_novelty_and_obstacle() {
    let mut scout=Scout::default();
    let mut s=SensorFrame { acceleration:[0.,9.81,0.], ..Default::default() };
    let mut step=|scan:SensorFrame,n:usize| {
        let mut out=([0.;8],[0.;8],0);
        for _ in 0..n {
            out=scout.tick(scan,[0.2;8],1./240.);
            assert!(out.0.iter().all(|p|(-1.0..=1.).contains(p)));
            assert!(out.1.iter().all(|a|a.abs()<0.28));
        }
        out
    };
    assert_eq!(step(s,260).0,[STANCE;8]);
    s.contacts=255;
    let (pulls,yaw,mode)=step(s,225);
    assert_eq!(mode,WALK);
    assert!(pulls[0]>pulls[1] && yaw[0].abs()>0.01);
    s.range_mm=440;
    assert_eq!(step(s,10).2,LOOK);
    s.range_mm=99;
    assert_eq!(step(s,30).2,AVOID);
    s.range_mm=0;
    s.gyro[1]=1.;
    assert_eq!(step(s,270).2,WALK);
    s.contacts=0;
    assert!(step(s,240).0.iter().all(|p|(*p-STANCE).abs()<0.001));
}

#[test]
fn transfer_lifts_foot_and_alternates_sides() {
    let mut scout = Scout { mode: WALK, pace: 1., phase: 0.09, ..Default::default() };
    let mut s = SensorFrame { contacts: 255, acceleration: [0.,9.81,0.], ..Default::default() };
    let (pull, stance, _) = scout.tick(s,[0.;8],1./480.);
    assert!(pull[0]<0. && pull[1]==STANCE);
    assert!(stance[0]<0.);
    s.contacts &= !1;
    scout.phase = 0.59;
    let (_, swing, _) = scout.tick(s,[0.;8],1./480.);
    assert!(swing[0]>0.);
    scout.phase = 0.59;
    s.contacts = 255;
    let (pull, _, _) = scout.tick(s,[0.;8],1./480.);
    assert!(pull[1]<0. && pull[0]==STANCE);
}

#[test]
fn exploratory_reach_waits_for_clearance_then_touchdown() {
    let mut scout = Scout { mode: LOOK, probe_leg: 1, ..Default::default() };
    let mut scan = SensorFrame { contacts: 255, acceleration: [0.,9.81,0.], ..Default::default() };
    let dt = 1./480.;
    for _ in 0..360 {
        let (_,yaw,mode)=scout.tick(scan,[0.;8],dt);
        assert_eq!(mode,LOOK);
        assert_eq!(yaw[1],0.);
    }
    scan.contacts &= !2;
    for _ in 0..240 {
        let (lift,yaw,mode)=scout.tick(scan,[0.;8],dt);
        assert_eq!(mode,LOOK);
        assert!(yaw[1]<0. && yaw[1]>=-0.19);
        assert_eq!(lift[0],STANCE);
    }
    scan.contacts |= 2;
    assert_eq!(scout.tick(scan,[0.;8],dt).2,TURN);
}
