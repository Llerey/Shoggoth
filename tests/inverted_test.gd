extends SceneTree
func _initialize():
    run.call_deferred()
func run():
    var sim=load("res://scenes/Habitat.tscn").instantiate()
    var spider=sim.get_node("Spider")
    spider.rotation.z=PI
    spider.position.y=.034
    root.add_child(sim)
    var sensor=spider.get_node("TerrainSensors")
    var body=spider.get_node("Base")
    var max_radius=0.
    var yaw=0.
    for tick in 4*Engine.physics_ticks_per_second:
        await physics_frame
        if tick<3*Engine.physics_ticks_per_second: continue
        var i=0
        for tag in ["L1","R1","L2","R2","L3","R3","L4","R4"]:
            var tip=spider.get_node(tag+"Tarsus/"+tag+"Tip")
            var p=body.to_local(tip.global_position)*1000
            max_radius=maxf(max_radius,Vector2(p.x,p.z-11).length())
            yaw=maxf(yaw,absf(sensor.SideDegrees(i)))
            i+=1
    print("Inverted up Y ",body.global_basis.y.y," radius mm ",max_radius," yaw ",yaw)
    quit(0 if body.global_basis.y.y<-.65 and max_radius<26 else 1)
