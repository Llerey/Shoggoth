# Shoggoth

Can a robotic tarantula walk without dragging its belly or sliding its feet? Shoggoth is where I test that before printing the parts.

[![A simulated eight-legged robot walking across a grid in Godot](media/preview.webp)](media/walk.mp4?raw=true)

[Watch the 15-second simulation (MP4)](media/walk.mp4?raw=true)

The Rust controller reads foot contacts, an IMU and a range sensor. C# sends its commands to 24 simulated joints. Godot 4.8 and Jolt handle the physics. The actuator torque is still an estimate.

The [controller](firmware/) and [simulation code](scripts/) are public. Running the spider requires access to the private `Atlach-Nacha` submodule.

[Source available for personal evaluation](LICENSE). Contributions require explicit permission to reuse them commercially.
