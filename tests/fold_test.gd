extends SceneTree
func _initialize():
    run.call_deferred()
func run():
    var spider=load("res://private/scenes/Spider.tscn").instantiate()
    spider.get_node("Base").freeze=true
    root.add_child(spider)
    var sensor=spider.get_node("TerrainSensors")
    sensor.set_physics_process(false)
    spider.set("PreloadN",50.)
    var ok=true
    var tips=[]
    var rest=[]
    for id in ["L1","R1","L2","R2","L3","R3","L4","R4"]:
        assert(spider.has_node("Base/"+id+"HipStator"))
        assert(spider.has_node(id+"Femur/"+id+"KneeStator"))
        assert(spider.has_node(id+"Tibia/"+id+"AnkleStator"))
        tips.append(spider.get_node(id+"Tarsus/"+id+"Tip"))
        var start=tips.back().global_position*1000
        rest.append(Vector2(start.x,start.z-11).length())
    for pose in ["lift","walk","fold","walk"]:
        for tick in 2*Engine.physics_ticks_per_second:
            await physics_frame
            for i in 8:
                if pose=="lift": sensor.RaiseLeg(i,.22)
                elif pose=="fold": sensor.FoldLeg(i,minf(1,tick/380.))
                else: sensor.DriveLeg(i,.31,0)
        var radii=[]
        var max_side=0.
        for i in 8:
            var p=tips[i].global_position*1000
            max_side=maxf(max_side,absf(sensor.SideDegrees(i)))
            radii.append(Vector2(p.x,p.z-11).length())
        print(pose," hip ",sensor.HipDegrees(0)," side ",sensor.SideDegrees(0)," foot ",sensor.AnkleDegrees(0)," tip radii mm ",radii.min()," .. ",radii.max()," max yaw ",max_side," tip ",tips[0].global_position*1000)
        if pose=="fold": ok=ok and radii.max()<25 and radii.min()>11
        if pose=="walk":
            for i in 8: ok=ok and absf(radii[i]-rest[i])<1.
        if pose=="lift": ok=ok and sensor.HipDegrees(0)>20
    quit(0 if ok else 1)
