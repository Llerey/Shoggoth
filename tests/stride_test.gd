extends SceneTree

func _initialize():
    measure.call_deferred()

func measure():
    var sim=load("res://scenes/Habitat.tscn").instantiate()
    root.add_child(sim)
    var floor_y=sim.get_node("Floor").global_position.y
    var spider=sim.get_node("Spider")
    if not OS.get_cmdline_user_args().is_empty() and OS.get_cmdline_user_args()[0].is_valid_float(): spider.set("PreloadN",float(OS.get_cmdline_user_args()[0]))
    var shells=[spider.get_node("Base"),spider.get_node("Abdomen")]
    var points=[]
    for body in shells:
        var vertices=body.get_node("Geometry").mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
        points.append(vertices)
    var feet=[]
    var tips=[]
    var shins=[]
    var axes=[]
    var low=[]
    var high=[]
    var contact_ticks=[]
    for id in ["L1","R1","L2","R2","L3","R3","L4","R4"]:
        # Sensitivity test for the uncontrolled third rotational degree of freedom.
        if OS.get_cmdline_user_args().has("free-roll"):
            var joint=spider.get_node(id+"Hip")
            joint.set("angular_limit_z/lower_angle",-.25)
            joint.set("angular_limit_z/upper_angle",.25)
        var foot=spider.get_node(id+"Tarsus")
        feet.append(foot)
        shins.append(spider.get_node(id+"Tibia"))
        axes.append(spider.get_node(id+"Ankle").basis.x)
        low.append(INF)
        high.append(-INF)
        contact_ticks.append(0)
        tips.append(foot.get_node(id+"Tip"))
    var previous=PackedVector3Array()
    previous.resize(8)
    var last_contacts=0
    var lift=PackedFloat32Array()
    lift.resize(8)
    var slide=0.
    var minimum=[INF,INF]
    var min_support=8
    var touched=false
    var fps=Engine.physics_ticks_per_second
    var start: Transform3D
    for tick in 8*fps:
        await physics_frame
        if tick<fps/2: continue
        if tick==fps/2: start=shells[0].global_transform
        var count=0
        var contacts=0
        for i in 8:
            var now=tips[i].global_position
            var relative=shins[i].global_basis.inverse()*feet[i].global_basis
            var bend=rad_to_deg(Vector3.UP.signed_angle_to(relative.y,axes[i]))
            low[i]=minf(low[i],bend)
            high[i]=maxf(high[i],bend)
            if feet[i].get_contact_count()>0:
                contact_ticks[i]+=1
                count+=1
                contacts|=1<<i
                if last_contacts & (1<<i):
                    slide+=(now-previous[i]).slide(Vector3.UP).length()
            else:
                lift[i]=maxf(lift[i],now.y-floor_y)
            previous[i]=now
        last_contacts=contacts
        min_support=mini(count,min_support)
        for k in 2:
            var shell=shells[k]
            touched=touched or shell.get_contact_count()>0
            if tick%(fps/40)==0:
                for v in shell.global_transform*points[k]:
                    minimum[k]=minf(minimum[k],v.y-floor_y)
    var delta=start.affine_inverse()*shells[0].global_transform
    print("Travel mm ",delta.origin*1000,"   support ",min_support,"   stance travel mm ",slide*1000)
    print("Clearance mm ",minimum[0]*1000," / ",minimum[1]*1000,"   lift m ",lift)
    var ok=not touched and minimum.min()>0 and min_support>=4 and delta.origin.z>0
    for i in 8:
        var motion=high[i]-low[i]
        print(feet[i].name,"   ankle range deg ",snappedf(motion,.1),"   contact % ",round(100.*contact_ticks[i]/(7.5*fps)))
        ok=ok and lift[i]>.001 and motion>4.
    quit(0 if ok else 1)
