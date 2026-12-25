extends SceneTree
func _initialize():
    run.call_deferred()
func run():
    var args=OS.get_cmdline_user_args()
    var sim=load("res://scenes/Habitat.tscn").instantiate()
    root.add_child(sim)
    var spider=sim.get_node("Spider")
    var sensor=spider.get_node("TerrainSensors")
    var walk=args.has("walk")
    spider.set("PreloadN",float(args[0]))
    sensor.set_physics_process(walk)
    var fps=Engine.physics_ticks_per_second
    var base=spider.get_node("Base")
    var rear=spider.get_node("Abdomen")
    var pos=base.global_position
    var touch=false
    var active=0.
    var power=0.
    var watts=0.
    var worst=0.
    var count=0
    var axes=[]
    for joint in spider.get_children():
        if joint is Generic6DOFJoint3D and joint.get("angular_motor_x/enabled"):
            axes.append([joint.get_node(joint.node_a),joint.get_node(joint.node_b),joint.basis.x])
    assert(axes.size()==24)
    for tick in (5 if walk else 2)*fps:
        await physics_frame
        if not walk:
            for i in 8: sensor.DriveLeg(i,.31,0.)
        if tick<fps/2: continue
        touch=touch or base.get_contact_count()>0 or rear.get_contact_count()>0
        active+=sensor.get("ActiveDrives")
        power+=sensor.get("MechanicalBoundW")
        watts+=sensor.get("EstimatedWatts")
        count+=1
        for axis in axes:
            var q=axis[0].global_basis.inverse()*axis[1].global_basis
            worst=maxf(worst,absf(Vector3.UP.signed_angle_to(q.y,axis[2])))
    print(args," mass ",spider.get("TotalGrams")," displacement mm ",1000*(base.global_position-pos)," contact ",touch," max pitch deg ",rad_to_deg(worst)," active ",active/count," mech bound W ",power/count," electrical W ",watts/count)
    quit()
