// Cook et al., Nature 2019, doi:10.1038/s41586-019-1352-7.
// OpenWorm ConnectomeToolbox, cect/cache/Cook2019HermReader.json.
// cook2019.dat: names, then source index, target index, Generic_CS, Generic_GJ.
// Only neurons and body-wall muscles. Symmetric gaps stored in both directions.
use super::SensorFrame;
use std::sync::OnceLock;

const N: usize = 302;
const CELLS: usize = N + 95;
const LEGS: usize = 8;
struct Edge { from: usize, to: usize, chemical: f32, gap: f32 }
struct Circuit {
    edges: Vec<Edge>,
    sensors: [usize; LEGS],
    muscles: Vec<(usize, usize, f32)>,
}

fn circuit() -> &'static Circuit {
    static NET: OnceLock<Circuit> = OnceLock::new();
    NET.get_or_init(|| {
        let mut lines = include_str!("cook2019.dat").lines();
        let names: Vec<_> = lines.next().unwrap().split_whitespace().collect();
        assert_eq!(names.len(), CELLS);
        let sensors = ["ASHL","ASHR","ALML","ALMR","PVDL","PVDR","PLML","PLMR"]
            .map(|name| names.iter().position(|&x| x == name).unwrap());
        let mut muscles = Vec::new();
        for (i, name) in names.iter().enumerate().skip(N) {
            // Six adjacent muscle positions per pair of legs, retain L/R.
            let position = name[3..].parse::<usize>().unwrap()-1;
            let leg = 2*(position/6) + usize::from(name.as_bytes()[2]==b'R');
            let sign = if name.as_bytes()[1]==b'D' {1.} else {-1.};
            muscles.push((i,leg,sign));
        }
        let mut chemical_in = [0.; CELLS];
        let mut gap_in = [0.; CELLS];
        let mut edges = Vec::new();
        for line in lines {
            let mut fields = line.split_whitespace().map(|s| s.parse::<usize>().unwrap());
            let [from,to,c,g] = std::array::from_fn(|_| fields.next().unwrap());
            let src = names[from];
            // Polarity approximation, not part of the anatomical dataset.
            let inhibitory = src.starts_with("DD") || src.starts_with("VD")
                || src.starts_with("RME") || matches!(src,"RIS"|"AVL"|"DVB");
            chemical_in[to] += c as f32;
            gap_in[to] += g as f32;
            edges.push(Edge {from,to,chemical: c as f32 * if inhibitory {-1.} else {1.},gap:g as f32});
        }
        for e in &mut edges {
            e.chemical /= chemical_in[e.to].max(1.);
            e.gap /= gap_in[e.to].max(1.);
        }
        Circuit {edges,sensors,muscles}
    })
}

pub struct Worm {
    scout: super::scout::Scout,
    v: [f32; CELLS],
    contact: [bool; LEGS],
    reference_mm: i32,
    motion: f32,
    motion_hold: f32,
    touch: [f32; LEGS],
}

#[repr(C)]
pub struct Output {
    pulls: [f32; LEGS],
    yaw: [f32; LEGS],
    mode: i32,
    active: i32,
    motion: f32,
}

impl Worm {
    fn new() -> Self {
        Self {scout:Default::default(), reference_mm:0, motion:0., motion_hold:0., v:[0.;CELLS],contact:[false;LEGS],touch:[0.;LEGS]}
    }

    fn muscles(&mut self, scan: SensorFrame, stimulus:u8, dt:f32)->[f32;LEGS] {
        let net = circuit();
        let mut input = [0.;CELLS];
        // Relative range change only. Suppress changes while turning or jolting.
        let norm = |v: [f32;3]| v.iter().map(|x| x*x).sum::<f32>().sqrt();
        let omega = norm(scan.gyro);
        let shock = (norm(scan.acceleration)-9.81).abs();
        self.motion_hold -= dt;
        if scan.range_mm == 0 || omega > 0.35 || shock > 2.0 {
            self.reference_mm = 0;
            self.motion_hold = 0.;
        } else if self.reference_mm == 0 {
            self.reference_mm = scan.range_mm;
        } else {
            let delta = self.reference_mm - scan.range_mm;
            if delta.abs() >= 12 {
                self.motion = delta.signum() as f32;
                self.motion_hold = 0.18;
                self.reference_mm = scan.range_mm;
            }
        }
        if self.motion_hold <= 0. { self.motion = 0.; }
        for leg in 0..LEGS {
            let contact = scan.contacts & (1 << leg) != 0;
            if contact && !self.contact[leg] { self.touch[leg] = 0.65; }
            self.contact[leg] = contact;
            let pressed = stimulus & (1<<leg) != 0;
            input[net.sensors[leg]] = if pressed {2.0} else {self.touch[leg]};
            self.touch[leg] *= (-dt/0.12).exp();
        }
        // Robot-specific mapping. ASH receives proximity; PVD receives impacts.
        let near = if scan.range_mm>0 { (1.-scan.range_mm as f32/150.).max(0.) } else {0.};
        for side in 0..2 {
            input[net.sensors[side]] += near + self.motion.max(0.);
            input[net.sensors[4+side]] += ((shock-3.)*0.1).clamp(0.,1.);
        }
        // Graded, leaky units. All currents use the previous frame's potentials.
        for e in &net.edges {
            let pre = self.v[e.from];
            input[e.to] += 0.95*e.chemical*pre + 0.45*e.gap*(pre-self.v[e.to]);
        }
        for (i,v) in self.v.iter_mut().enumerate() {
            let tau = if i<N {0.055} else {0.10};
            let target = input[i].max(0.).tanh();
            *v += (target-*v)*(1.-(-dt/tau).exp());
        }
        let mut pulls = [0f32;LEGS];
        for &(i,leg,sign) in &net.muscles {
            pulls[leg] += sign*self.v[i];
        }
        for p in &mut pulls { *p = (p.abs()*7.5).tanh(); }
        pulls
    }

    fn tick(&mut self, scan: SensorFrame, stimulus: u8, dt: f32) -> Output {
        let response=self.muscles(scan,stimulus,dt);
        let (pulls,yaw,mode)=self.scout.tick(scan,response,dt);
        Output {pulls,yaw,mode,motion:self.motion,active:self.v[..N].iter().filter(|&&v| v>0.01).count() as i32}
    }
}

#[unsafe(no_mangle)]
pub extern "C" fn worm_new() -> *mut Worm { Box::into_raw(Box::new(Worm::new())) }

#[unsafe(no_mangle)]
pub unsafe extern "C" fn worm_free(worm: *mut Worm) { drop(unsafe {Box::from_raw(worm)}); }

#[unsafe(no_mangle)]
pub extern "C" fn worm_step(worm: &mut Worm, scan: SensorFrame, stimulus: u8, dt: f32) -> Output {
    worm.tick(scan, stimulus, dt)
}

#[test]
fn quiet_without_input_and_recovers_after_touch() {
    let mut responses = Vec::new();
    for stimulus in [0,1,4,16,64,255] {
        let mut worm = Worm::new();
        let mut peak = [0f32; LEGS];
        for frame in 0..600 {
            let out = worm.muscles(
                SensorFrame { acceleration: [0.,9.81,0.], ..SensorFrame::default() },
                if frame < 120 { stimulus } else { 0 },
                1./120.,
            );
            for (max, pull) in peak.iter_mut().zip(out) {
                assert!((0.0..=1.0).contains(&pull));
                *max = max.max(pull);
            }
            if frame == 599 { assert!(worm.v.iter().all(|v| *v<0.01)); }
        }
        if stimulus == 0 {
            assert_eq!(peak, [0.; LEGS]);
        } else {
            assert!(peak.iter().any(|&x| x > 0.05));
            assert!(!responses.contains(&peak));
            responses.push(peak);
        }
    }
}

#[test]
fn range_change_is_relative_and_resets_on_turns() {
    let mut w = Worm::new();
    let mut scan = SensorFrame { acceleration: [0.,9.81,0.], range_mm:300, ..SensorFrame::default() };
    assert_eq!(w.tick(scan,0,0.01).motion,0.);
    scan.range_mm = 260;
    assert_eq!(w.tick(scan,0,0.01).motion,1.);
    scan.range_mm = 290;
    assert_eq!(w.tick(scan,0,0.01).motion,-1.);
    scan.gyro[1] = 1.;
    scan.range_mm = 150;
    assert_eq!(w.tick(scan,0,0.01).motion,0.);
    scan.gyro[1] = 0.;
    scan.range_mm = 0;
    assert_eq!(w.tick(scan,0,0.01).motion,0.);
}
