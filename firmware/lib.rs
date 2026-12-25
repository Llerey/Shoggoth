mod scout;
mod worm;

#[repr(C)]
#[derive(Default, Clone, Copy)]
pub struct SensorFrame {
    acceleration: [f32; 3], // specific force, m/s², body axes
    gyro: [f32; 3], // rad/s
    range_mm: i32, // zero when the optical return is invalid
    contacts: u32, // L1, R1, ... L4, R4
}

// Normalized bending envelope in quadrature with a common longitudinal
// excitation. The stand supplies the actual direction, no encoder assumed.
#[repr(C)]
pub struct Bend {
    pub x:f32,
    pub y:f32,
}

#[unsafe(no_mangle)]
pub extern "C" fn point_ball(x:f32,y:f32,nx:f32,ny:f32,nz:f32)->Bend {
    if !x.is_finite() || !y.is_finite() || !(0.99..=1.01).contains(&nx.hypot(ny).hypot(nz)) {
        return Bend{x:0.,y:0.};
    }
    // Signed hinge angle remains observable on both sides of straight.
    let pitch=nx.atan2(nz);
    let side=ny.atan2(nx.hypot(nz));
    let dx=x.clamp(-10_f32.to_radians(),135_f32.to_radians())-pitch;
    let dy=y.clamp(-25_f32.to_radians(),25_f32.to_radians())-side;
    let gain=7_f32.min(1./dx.hypot(dy).max(1e-7));
    Bend{x:gain*dx,y:gain*dy}
}

#[test]
fn bending_stays_normalized_and_stops_on_invalid_direction(){
    let r=point_ball(1.,0.3,0.,0.,1.);
    assert!((r.x.hypot(r.y)-1.).abs()<1e-6 && r.x>r.y);
    let r=point_ball(1.,1.,0.,0.,0.);
    assert_eq!((r.x,r.y),(0.,0.));
    let r=point_ball(2.3,0.,1.,0.,0.);
    assert!(r.x>0.);
}
