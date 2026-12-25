extends SceneTree

func _initialize():
    measure.call_deferred()

func measure():
    var spider=load("res://private/scenes/Spider.tscn").instantiate()
    spider.get_node("Base").freeze=true
    root.add_child(spider)
    spider.set("PreloadN",60.)
    var sensor=spider.get_node("TerrainSensors")
    sensor.set_physics_process(false)
    var fps=Engine.physics_ticks_per_second
    var ids=["L1","R1","L2","R2","L3","R3","L4","R4"]
    var initial=[]
    var ok=true
    for command in [.31,1.0,-1.0,.31]:
        for tick in 3*fps/2:
            await physics_frame
            for i in 8:
                sensor.DriveLeg(i,command,0.)
        var angles=[]
        var forces=[]
        for i in 8:
            var id=ids[i]
            var hip=spider.get_node(id+"Femur").global_position
            var knee=spider.get_node(id+"Tibia").global_position
            var tip=spider.get_node(id+"Tarsus/"+id+"Tip").global_position
            var angle=rad_to_deg((knee-hip).angle_to(tip-knee))
            angles.append(angle)
            forces.append(sensor.HipLimit(i))
            if command<0: ok=ok and angle<initial[i]-1
            elif command>.9: ok=ok and angle>initial[i]+1
            elif initial.size()==8: ok=ok and absf(angle-initial[i])<1 and forces[i]>0
        if initial.is_empty(): initial=angles
        print("Command ",command,"   bend deg ",angles.min()," .. ",angles.max(),"   mNm ",forces.min()," .. ",forces.max())
    quit(0 if ok else 1)
