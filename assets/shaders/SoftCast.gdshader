shader_type spatial;

// Interpolate the two rigid endpoints only in the silicone neck.
uniform vec3 along;
uniform float start;
uniform float finish;
instance uniform vec3 local_x = vec3(1.,0.,0.);
instance uniform vec3 local_y = vec3(0.,1.,0.);
instance uniform vec3 local_z = vec3(0.,0.,1.);
instance uniform vec3 shift;

void vertex() {
    float weight = smoothstep(start, finish, dot(VERTEX, along));
    mat3 turn = mat3(local_x,local_y,local_z);
    VERTEX = mix(VERTEX,turn*VERTEX+shift,weight);
    NORMAL = normalize(mix(NORMAL,turn*NORMAL,weight));
}
void fragment() {
    ALBEDO = pow(COLOR.rgb, vec3(2.2));
    ROUGHNESS = .68;
}
