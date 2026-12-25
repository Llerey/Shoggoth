extends SceneTree
func _initialize():
    run.call_deferred()

func run():
    var scene=load("res://scenes/Habitat.tscn").instantiate()
    root.add_child(scene)
    var floor_y=scene.get_node("Floor").global_position.y
    var spider=scene.get_node("Spider")
    var bodies=spider.find_children("*","RigidBody3D",false,false)
    var sensor=spider.get_node("TerrainSensors")
    sensor.set_physics_process(false)
    var feet=[]
    for leg in ["L1","R1","L2","R2","L3","R3","L4","R4"]:
        feet.append(spider.get_node(leg+"Tarsus"))
    var fps=Engine.physics_ticks_per_second
    var args=OS.get_cmdline_user_args()
    var effort=1.0
    var lead=0.0
    for arg in args:
        if arg.begins_with("pull="): effort=clampf(arg.trim_prefix("pull=").to_float(),0,1)
        if arg.begins_with("delay="): lead=clampf(arg.trim_prefix("delay=").to_float(),-.03,.08)
    var peak=0.
    var flight=0
    var air=0
    var minimum=8
    var touched=false
    var height=0.
    var settled=0.
    var low=1.
    var top=0.
    for tick in 3*fps:
        await physics_frame
        var time=tick/float(fps)
        var speed=0.
        var mass=0.
        height=0.
        var ground=false
        for body in bodies:
            var com=body.global_transform*body.center_of_mass
            height+=body.mass*(com.y-floor_y)
            speed+=body.mass*body.linear_velocity.y
            mass+=body.mass
            if body.get_contact_count()>0:ground=true
        height/=mass
        if tick==fps/2:settled=height
        if tick>fps/2:
            var support=feet.filter(func(f):return f.get_contact_count()>0).size()
            minimum=min(minimum,support)
            if spider.get_node("Base").get_contact_count() or spider.get_node("Abdomen").get_contact_count():touched=true
            low=min(low,height)
            if time>1.45:
                air=0 if ground else air+1
                flight=max(flight,air)
                peak=max(peak,speed/mass)
                top=max(top,height)
        for i in 8:
            var release=1.55+lead*float(3-i/2)
            if args.has("reach") and i<4:
                release=1.87 if i<2 else 1.72
            var pull=0.38 if time<=.55 else (effort if time<release else -1.)
            var yaw=0.
            if args.has("reach") and i<2 and time>1.10 and time<release:
                yaw=.16 if i==0 else -.16
            sensor.DriveLeg(i,pull,yaw)
    print(args," COM mm ",settled*1000," crouch ",low*1000," peak ",top*1000,
          " upward m/s ",peak," min support ",minimum," airborne ms ",1000.*flight/fps," shell contact ",touched)
    quit()
