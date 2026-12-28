#version 300 es
precision highp float;
uniform sampler2D baseMap,nightMap,cloudMap;
uniform vec2 screen,aim,mouse;
uniform vec3 phase;
uniform float t;
out vec4 pixel;

float hash(vec2 p){
    vec3 v=fract(p.xyx*vec3(.1031,.103,.0973));
    v+=dot(v,v.yzx+33.33);
    return fract((v.x+v.y)*v.z);
}
float noise(vec2 p){
    vec2 a=floor(p),f=fract(p);
    f=f*f*(3.-2.*f);
    return mix(mix(hash(a),hash(a+vec2(1,0)),f.x),
               mix(hash(a+vec2(0,1)),hash(a+1.),f.x),f.y);
}
float stars(vec2 pos,float density){
    vec2 p=pos*density;
    float s=hash(floor(p));
    vec2 d=fract(p)-.2-.6*vec2(fract(s*734.),fract(s*147.));
    return smoothstep(.922,1.,s)*exp(-dot(d,d)*440.)*(.7+.3*sin(s*473.+t*.91));
}
#ifdef EARTH
const float pi=3.14159265;
vec3 earth(vec2 pos){
    vec2 p=(pos+vec2(0,.56)+mouse*.006)/.93;
    float r=length(p);
    // Rotate one distant light behind the limb as local time advances.
    float angle=dot(phase,vec3(.57,1.86,3.02));
    vec2 bearing=normalize(vec2(-.84,.54));
    vec3 sunDirection=vec3(bearing*sin(angle),cos(angle));
    float facing=dot(p/max(r,.001),bearing);
    float grazing=phase.y*smoothstep(.62,1.,facing);
    vec3 rim=mix(vec3(.105,.43,.91),vec3(1.,.58,.25),grazing);
    float rimPower=.49+.34*phase.x+.21*facing;
    if(r>1.){
        vec3 space=vec3(.001,.004,.017)+vec3(.64,.78,1.)*(stars(pos,106.)*.77+stars(pos,45.)*.53);
        return space+rim*rimPower*(.76*exp((1.-r)*155.)+.09*exp((1.-r)*26.));
    }
    vec3 n=vec3(p,sqrt(max(0.,1.-r*r)));
    float latitude=aim.y+.009*sin(t*.047);
    float elevation=n.y*cos(latitude)+n.z*sin(latitude);
    float depth=n.z*cos(latitude)-n.y*sin(latitude);
    float longitude=aim.x+.018*sin(t*.038);
    vec2 uv=vec2(.5+(atan(n.x,depth)+longitude)/(2.*pi),.5-asin(clamp(elevation,-1.,1.))/pi);
    vec3 day=texture(baseMap,uv).rgb;
    vec3 night=texture(nightMap,uv).rgb;
    float clouds=texture(cloudMap,uv-vec2(t*.00036,0)).r;
    float light=dot(n,sunDirection);
    float lit=smoothstep(-.19,.15,light);
    float water=smoothstep(.045,.23,day.b-day.r);
    vec3 surface=day*mix(vec3(.94,.96,.95),vec3(.54,.73,.88),water);
    vec3 halfVector=normalize(sunDirection+vec3(0.,0.,1.));
    float glint=pow(max(dot(n,halfVector),0.),42.)*water;
    surface+=vec3(.085,.097,.102)*glint;
    float cloudShadow=texture(cloudMap,uv-vec2(t*.00036+.0015,-.001)).r;
    surface*=1.-.21*cloudShadow;
    vec3 bright=mix(surface,vec3(.94,.96,1.),clouds*.90);
    float twilight=phase.y*(1.-smoothstep(.04,.52,abs(light)));
    bright*=mix(vec3(1.),vec3(1.21,.88,.68),twilight);
    bright*=.27+.72*sqrt(max(light,0.));
    vec3 dark=night*vec3(1.38,1.13,.88)+day*vec3(.036,.064,.115)+clouds*vec3(.06,.1,.17);
    float edge=1.-n.z;
    vec3 haze=rim*rimPower*(pow(edge,3.)*.72+.075*edge);
    vec3 color=mix(dark,bright,lit);
    color+=vec3(.092,.034,.014)*twilight*exp(-abs(light)*7.);
    return mix(color,rim*.82+vec3(.16),pow(edge,12.)*.75)+haze*(1.-color);
}
#endif
#ifdef PRAIRIE
vec3 meadow(vec2 p){
    float foreground=1.-smoothstep(.0,.31,p.y);
    float wind=noise(p*vec2(10.,4.)-vec2(t*.64,t*.1));
    float sway=sin(21.*p.x+9.*p.y-t*2.6)*.34+wind-.5;
    vec2 uv=p;
    uv.x+=foreground*(.009*sway+mouse.x*.003);
    uv.y+=foreground*.0019*sway;
    uv.x+=smoothstep(.55,.69,p.y)*sin(p.x*3.14159)*.044*sin(t*.089);
    vec3 base=texture(baseMap,vec2(uv.x,1.-uv.y)).rgb;
    float sky=smoothstep(.49,.55,p.y);
    vec2 q=p*vec2(1.6,1.);
    float clouds=smoothstep(.17,.82,base.r);
    float moon=distance(q,vec2(1.01,.844));
    float lum=dot(base,vec3(.28,.58,.14));
    vec3 night=vec3(.011,.025,.065)+lum*vec3(.10,.20,.31);
    night+=sky*vec3(.03,.09,.16)*(1.-smoothstep(.51,.86,p.y));
    night+=vec3(.76,.87,1.)*sky*(1.-clouds)*(stars(q,75.)+stars(q,151.)*.7+
             (1.-smoothstep(.030,.0315,moon))+.63*exp(-moon*22.)+.1*exp(-moon*4.));
    vec3 gold=base*vec3(1.12,.65,.38)+vec3(.13,.032,.042);
    float sun=length(q-vec2(.98,.581));
    vec3 twilight=mix(gold,vec3(.21,.13,.33)+clouds*vec3(.46,.31,.32),sky*smoothstep(.56,.99,p.y));
    twilight+=sky*vec3(1.,.55,.16)*(.92*exp(-sun*4.)+1.-smoothstep(.023,.025,sun));
    vec3 c=base*phase.x+night*phase.z+twilight*phase.y;
    return c*(1.+foreground*(wind-.5)*.115);
}
#endif
#ifdef SUMMITS
float billows(vec2 point,float time){
    // Shear successive layers so fine wisps curl over the larger cloud banks.
    vec2 warp=vec2(noise(point*.72+vec2(0.,time*.13)),
                   noise(point*.91-vec2(time*.09,0.)))-.5;
    point+=warp*.84;
    mat2 turn=mat2(1.68,1.21,-1.21,1.68);
    float field=.52*noise(point);
    point=turn*point+vec2(.13*time,0.);
    field+=.27*noise(point);
    point=turn*point-vec2(0.,.18*time);
    field+=.14*noise(point);
    return field+.07*noise(turn*point);
}
vec3 cloudsOverPeaks(vec2 p){
    vec2 uv=vec2(p.x,1.-p.y);
    vec3 base=texture(baseMap,uv).rgb;
    float depth=smoothstep(.32,.97,uv.y);
    float mist=smoothstep(.17,.52,base.b)*smoothstep(.28,.51,uv.y);
    float rolling=0.,wisp=0.;
    if(mist>0.){
        vec2 flow=vec2(uv.x-.33*uv.y,uv.y);
        float farBank=billows(flow*vec2(9.,24.)-vec2(t*.156,0.),t);
        float nearBank=billows(flow*vec2(6.,15.)-vec2(t*.322,t*.052),t);
        rolling=mix(farBank,nearBank,depth);
        wisp=smoothstep(.39,.76,farBank+.26*(nearBank-.5));
    }
    vec3 c=base;
    // The source sunset is on the right. Keep its low disk only at dusk.
    vec2 q=uv*vec2(1.6,1.);
    float radius=length(q-vec2(1.294,.273));
    float luma=dot(c,vec3(.27,.62,.11));
    float sky=(1.-smoothstep(.19,.34,uv.y))*smoothstep(.36,.65,c.r);
    sky=max(sky,1.-smoothstep(.065,.103,uv.y));
    float sunMask=1.-smoothstep(.01,.045,radius);
    float stone=(1.-smoothstep(.13,.49,c.b))*smoothstep(.295,.43,uv.y);
    float neutral=mix(luma,.745,sunMask);
    vec3 daylight=vec3(.94,1.,1.05)*neutral+vec3(.012,.036,.062);
    daylight+=stone*(c-luma)*.47;
    daylight+=vec3(.095,.067,.035)*mist;
    daylight+=vec3(.061,.046,.023)*smoothstep(.41,.77,neutral);
    daylight+=vec3(.01,.034,.001)*stone*smoothstep(.14,.36,uv.y);
    float highCloud=smoothstep(.68,.93,luma)*(1.-sunMask);
    vec3 blue=mix(vec3(.18,.46,.79),vec3(.83,.91,.97),smoothstep(-.02,.31,uv.y));
    blue+=highCloud*vec3(.29,.22,.13);
    daylight=mix(daylight,blue,sky);
    vec3 dusk=c*vec3(.97,.9,.94);
    float shadow=1.-smoothstep(.12,.74,luma);
    dusk+=shadow*vec3(.004,.009,.036);
    dusk+=vec3(.067,.042,.011)*exp(-radius*7.);
    vec3 night=vec3(.014,.029,.066)+pow(neutral,1.59)*vec3(.325,.45,.61);
    vec3 nightSky=mix(vec3(.007,.016,.06),vec3(.105,.184,.32),smoothstep(.0,.29,uv.y));
    nightSky+=vec3(.74,.84,1.)*(stars(q,93.)+stars(q,49.)*.7);
    nightSky+=highCloud*vec3(.043,.053,.084);
    night=mix(night,nightSky,sky);
    vec3 color=daylight*phase.x+dusk*phase.y+night*phase.z;
    float body=smoothstep(.28,.75,rolling);
    vec3 light=phase.x*vec3(.99,.995,1.)+phase.y*vec3(1.,.816,.654)+phase.z*vec3(.38,.52,.72);
    vec3 shade=phase.x*vec3(.41,.54,.66)+phase.y*vec3(.365,.36,.465)+phase.z*vec3(.041,.085,.161);
    vec3 bank=mix(shade,light,body);
    color=mix(color,bank,mist*(.32+.29*depth));
    return mix(color,light,mist*wisp*.23);
}
#endif
void main(){
    vec2 pos=(gl_FragCoord.xy-screen*.5)/screen.y;
    vec2 p=pos*min(1.,1.6*screen.y/screen.x)/vec2(1.6,1.)+.5;
#ifdef EARTH
    pixel=vec4(earth(pos),1.);
#elif defined(PRAIRIE)
    pixel=vec4(meadow(p),1.);
#else
    pixel=vec4(cloudsOverPeaks(p),1.);
#endif
}
