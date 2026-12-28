// Local civil time. Day, sunset and night weights sum to one.
function lighting(date, mode) {
    if (mode === 1) return [1,0,0];
    if (mode === 2) return [0,1,0];
    if (mode === 3) return [0,0,1];
    const hour = date.getHours() + date.getMinutes()/60 + date.getSeconds()/3600;
    function fade(start, end) {
        const x = Math.max(0,Math.min(1,(hour-start)/(end-start)));
        return x*x*(3-2*x);
    }
    const day = fade(5.5,7) - fade(16.5,18);
    const dusk = fade(16.5,18) - fade(18.5,20);
    return [day,dusk,1-day-dusk];
}

function holiday(key, date, mode) {
    if (mode) return mode === 1;
    const month = date.getMonth()+1, day = date.getDate();
    if (key === 2) return month === 12 && (day === 24 || day === 25);
    if (month > 3) return false;
// Month and day of lunar New Year, Windows ChineseLunisolarCalendar, 1901–2100.
    const dates = [
        "0219 0208 0129 0216 0204 0125 0213 0202 0122 0210",
        "0130 0218 0206 0126 0214 0203 0123 0211 0201 0220",
        "0208 0128 0216 0205 0124 0213 0202 0123 0210 0130",
        "0217 0206 0126 0214 0204 0124 0211 0131 0219 0208",
        "0127 0215 0205 0125 0213 0202 0122 0210 0129 0217",
        "0206 0127 0214 0203 0124 0212 0131 0218 0208 0128",
        "0215 0205 0125 0213 0202 0121 0209 0130 0217 0206",
        "0127 0215 0203 0123 0211 0131 0218 0207 0128 0216",
        "0205 0125 0213 0202 0220 0209 0129 0217 0206 0127",
        "0215 0204 0123 0210 0131 0219 0207 0128 0216 0205",
        "0124 0212 0201 0122 0209 0129 0218 0207 0126 0214",
        "0203 0123 0210 0131 0219 0208 0128 0216 0205 0125",
        "0212 0201 0122 0210 0129 0217 0206 0126 0213 0203",
        "0123 0211 0131 0219 0208 0128 0215 0204 0124 0212",
        "0201 0122 0210 0130 0217 0206 0126 0214 0202 0123",
        "0211 0201 0219 0208 0128 0215 0204 0124 0212 0202",
        "0121 0209 0129 0217 0205 0126 0214 0203 0123 0211",
        "0131 0219 0207 0127 0215 0205 0124 0212 0202 0122",
        "0209 0129 0217 0206 0126 0214 0203 0124 0210 0130",
        "0218 0207 0127 0215 0205 0125 0212 0201 0121 0209",

    ];
    const year = date.getFullYear();
    const offset = year - 1901;
    if (offset < 0 || offset >= 200) return false;
    const start = dates[Math.floor(offset/10)].split(' ')[offset%10];
    const newYear = Date.UTC(year,Number(start.slice(0,2))-1,Number(start.slice(2)));
    const days = (Date.UTC(year,month-1,day)-newYear)/86400000;
    return days >= -1 && days <= 14;
}
const illumination = `
uniform vec3 phase;
uniform sampler2D ornaments;
uniform bool festive;
vec3 litScene(vec2 p) {
    vec3 base = texture(sceneTex,p).rgb;
    if (phase.z >= .99999) return base;
    float l = dot(base,vec3(.24,.62,.14));
    float aspect = 1.6;
#ifdef SNOW
    // Separate the smooth sky from the darker, textured mountain ridge.
    float skyline = .37 + .16*smoothstep(.04,.34,abs(p.x-.46));
    vec3 reference = texture(sceneTex,vec2(.46,p.y)).rgb;
    float similarity = 1.-smoothstep(.032,.081,length(base-reference));
    float sky = smoothstep(skyline-.075,skyline-.005,p.y)*similarity;
    sky = mix(sky,1.,smoothstep(.57,.71,p.y));
    sky *= smoothstep(.35,.381,p.y);
    float horizon = smoothstep(.36,.94,p.y);
    vec3 daylight = mix(vec3(.95,.98,1.),vec3(.19,.55,.88),horizon);
    vec3 sunset = mix(vec3(1.,.56,.26),vec3(.23,.18,.46),horizon);
    float clouds = noise(vec2(p.x*6.+uTime*.008,p.y*24.));
    daylight += .12*clouds;
    sunset += vec3(.18,.09,.045)*clouds;
    float lake = (1.-smoothstep(.23,.26,p.y))*(1.-smoothstep(.41,.64,p.x));
    vec3 snow = smoothstep(.01,.41,l)*vec3(.78,.82,.84);
    vec3 terrain = base*.45 + snow + vec3(.10,.18,.24);
    terrain = mix(terrain,base*.73+vec3(.25,.18,.12),smoothstep(.12,.35,base.r-base.b));
    vec3 rose = base*.61 + snow*vec3(.89,.51,.39) + vec3(.12,.075,.16);
    terrain += lake*vec3(.16,.28,.34);
    rose += lake*vec3(.34,.14,.08);
    vec2 sun = vec2(.36,.535);
#else
    float skyline = .53 + .19*smoothstep(.37,.74,p.x) + .23*smoothstep(.70,.84,p.x);
    float sky = smoothstep(skyline-.055,skyline+.045,p.y);
    float horizon = smoothstep(.48,1.,p.y);
    vec3 daylight = mix(vec3(.94,.96,.98),vec3(.33,.51,.66),horizon);
    vec3 sunset = mix(vec3(1.,.48,.18),vec3(.20,.17,.39),horizon);
    vec3 clouds = (base-vec3(.11,.14,.25))*.72;
    daylight += clouds;
    sunset += clouds;
    float river = (1.-smoothstep(.36,.42,p.y))*smoothstep(.04,.18,p.x)*(1.-smoothstep(.25,.43,p.x-.58*p.y));
    vec3 facade = vec3(.085,.12,.16)+sqrt(l)*vec3(.86,.94,1.);
    vec3 terrain = mix(facade,base,.22) + river*vec3(.12,.19,.20);
    vec3 rose = base*vec3(.78,.49,.41) + sqrt(l)*vec3(.63,.32,.27) + vec3(.06,.04,.11);
    rose += river*vec3(.24,.082,.01);
    vec2 sun = vec2(.29,.611);
#endif
    float radius = length((p-sun)*vec2(aspect,1.));
    sunset += vec3(1.,.65,.21)*(.68*exp(-radius*8.) + .72*(1.-smoothstep(.021,.024,radius)));
    return base*phase.z + mix(terrain,daylight,sky)*phase.x + mix(rose,sunset,sky)*phase.y;
}
vec3 landscape(vec2 p) {
    vec3 color = litScene(p);
    // Work in the source image's coordinates, before rain refraction and snowfall.
    vec2 local = (vec2(p.x,1.-p.y)*vec2(1600.,1000.)-vec2(1000.,280.))/vec2(600.,520.);
    if(festive && all(greaterThanEqual(local,vec2(0.))) && all(lessThanEqual(local,vec2(1.)))) {
        vec4 detail = texture(ornaments,local);
        color = color*(1.-detail.a)+detail.rgb;
    }
    return color;
}
`;

function seasonalShader(source) {
    return source.replace('void main(){',illumination+'\nvoid main(){')

        .replace('vec3 c=texture(sceneTex,p).rgb;', 'vec3 c=landscape(p);')
        .replace('vec3 c=texture(sceneTex,r).rgb;', 'vec3 c=landscape(r);')
        .replace('texture(sceneTex,r+vec2(.012,-.019)).rgb','landscape(r+vec2(.012,-.019))')
        .replace('c+=light(p,t)','c+=phase.z*light(p,t)')
        .replace('c+=vec3(.04,.34,.33)','c+=phase.z*vec3(.04,.34,.33)');
}

function decorations(host,key,gl) {
    const artwork = document.createElement('canvas');
    artwork.width=960;
    artwork.height=832;
    const paint=artwork.getContext('2d');
    paint.setTransform(1.6,0,0,1.6,-1600,-448);
    const texture=gl.createTexture();
    gl.activeTexture(gl.TEXTURE1);
    gl.bindTexture(gl.TEXTURE_2D,texture);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
    gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,1,1,0,gl.RGBA,gl.UNSIGNED_BYTE,null);
    gl.activeTexture(gl.TEXTURE0);
    const layer = document.createElement('canvas');
    layer.style.cssText='position:absolute;inset:0;pointer-events:none';
    const sky = layer.getContext('2d');
    let ctx=paint;
    const tau = Math.PI*2;
    const random = i => Math.abs(Math.sin(i*123.45)*743.31)%1;
    function dot(x,y,r,color) {
        ctx.beginPath();
        ctx.arc(x,y,r,0,tau);
        ctx.fillStyle=color;
        ctx.fill();
    }
    function glow(x,y,r,color) {
        const g=ctx.createRadialGradient(x,y,0,x,y,r);
        g.addColorStop(0,color);
        g.addColorStop(1,color.slice(0,7)+'00');
        dot(x,y,r,g);
    }
    function star(x,y,r) {
        glow(x,y,4*r,'#ffae32cc');
        ctx.beginPath();
        for(let i=0;i<10;i++){
            const angle=i*tau/10, size=i%2?r*.43:r;
            ctx.lineTo(x+Math.sin(angle)*size,y-Math.cos(angle)*size);
        }
        ctx.fillStyle='#fff2ae';
        ctx.fill();
    }
    function christmas(t,phase) {
        const power=.45*phase[0]+.72*phase[1]+phase[2];
        // Each run follows the underside of the fascia, with one shared corner bulb.
        const fascia=[[1151,665],[1199,612.5],[1264,657],[1415,668]];
        for(let run=0;run<3;run++){
            const [x,y]=fascia[run], [endX,endY]=fascia[run+1];
            const count=[10,11,23][run];
            for(let i=0;i<count+(run===2?1:0);i++){
                const u=i/count;
                const px=x+(endX-x)*u, py=y+(endY-y)*u;
                const size=run===2?1.04-.27*u:1.12;
                ctx.globalAlpha=power;
                glow(px,py,6.5*size,'#ff983682');
                glow(px,py,2.8*size,'#ffb544ee');
                ctx.globalAlpha=.76+.24*power;
                dot(px,py,size,'#fff1bb');
            }
        }
        ctx.globalAlpha=1;
        for(const [x,y,h,width] of [[1511,306,403,87],[1044,628,105,21],[1096,536,172,27]]) {
            star(x,y,h*.028);
            for(let tier=1;tier<=6;tier++){
                const span=width*[0,.18,.35,.49,.63,.74,.86][tier];
                const count=Math.max(3,Math.round(span/(h*.016)));
                for(let i=0;i<=count;i++){
                    const u=i*2/count-1;
                    const seed=i+tier*31;
                    const px=x+u*span;
                    const py=y+h*(tier*.145+.046*(1-u*u)+.017*u*Math.cos(tier)+.008*random(seed));
                    const color=['#ffbd43','#ff4438','#fff2ba','#ffa74c'][seed%4];
                    const r=Math.max(.74,h/224)*(.93+.19*Math.sin(t*2.7+seed));
                    ctx.globalAlpha=power;
                    glow(px,py,r*4.6,color+'ab');
                    ctx.globalAlpha=.9;
                    dot(px,py,r,color);
                    dot(px,py,r*.49,'#fffadc');
                }
            }
        }
        ctx.globalAlpha=1;
    }
    function lanternPalette([day,dusk,night]) {
        function tint(sun,twilight,dark) {
            const channels=sun.map((v,i)=>Math.round(v*day+twilight[i]*dusk+dark[i]*night));
            return 'rgb('+channels.join(',')+')';
        }
        return {
            center:tint([184,101,98],[222,114,78],[255,204,101]),
            silk:tint([150,66,70],[182,66,57],[255,73,38]),
            edge:tint([98,51,63],[113,41,50],[173,6,29]),
            trim:tint([176,143,107],[207,142,83],[255,191,71]),
            tassel:tint([133,52,60],[166,54,46],[250,52,32]),
            light:.10*dusk+night,
            opacity:.76*day+.87*dusk+.96*night
        };
    }
    function lantern(x,y,size,angle,palette) {
        ctx.save();
        ctx.translate(x,y);
        ctx.scale(size,size);
        ctx.rotate(angle);
        ctx.fillStyle='#211622';
        ctx.fillRect(-1.3,0,2.6,21);
        ctx.translate(0,46);
        ctx.globalAlpha*=palette.opacity;
        const silk=ctx.createRadialGradient(-6,4,1,0,0,34);
        silk.addColorStop(0,palette.center);
        silk.addColorStop(.57,palette.silk);
        silk.addColorStop(1,palette.edge);
        ctx.save();
        ctx.beginPath();
        ctx.ellipse(0,0,32,27,0,0,Math.PI*2);
        ctx.clip();
        ctx.fillStyle=silk;
        ctx.fillRect(-33,-28,66,56);
        // Closely spaced hoops, shaded crown and narrow vertical silk folds.
        ctx.strokeStyle='#410b1f61';
        ctx.lineWidth=1.3;
        for(let i=-24;i<=24;i+=5){
            ctx.beginPath();
            ctx.moveTo(-32,i);
            ctx.quadraticCurveTo(0,i+5,32,i);
            ctx.stroke();
        }
        const shade=ctx.createLinearGradient(0,-27,0,27);
        shade.addColorStop(0,'#140d20bc');
        shade.addColorStop(.28,'#140d2000');
        shade.addColorStop(.76,'#140d2000');
        shade.addColorStop(1,'#350b208c');
        ctx.fillStyle=shade;
        ctx.fillRect(-33,-28,66,56);
        ctx.strokeStyle='#ffbb7755';
        for(const r of [13,25]){
            ctx.beginPath();
            ctx.ellipse(0,0,r,27,0,0,tau);
            ctx.stroke();
        }
        ctx.restore();
        for(const top of [-28,23]){
            ctx.fillStyle='#39202a';
            ctx.fillRect(-12,top,24,5);
            ctx.fillStyle=palette.trim;
            ctx.fillRect(-12,top+2,24,2);
        }
        ctx.fillStyle=palette.tassel;
        ctx.fillRect(-1,28,2,12);
        dot(0,37,3,palette.trim);
        for(let i=-3;i<=3;i++)ctx.fillRect(i,40,1,15+random(i)*7);
        ctx.restore();
    }
    function balconies(t,phase) {
        const palette=lanternPalette(phase);
        // Anchor points are the two ends of each balcony lip in the city texture.
        for(const [x,y,dx,dy,n,size] of [
            [1375,378,76,-30,5,.21],
            [1307,609,46,5,4,.185],
            [1416,733,162,39,6,.29]
        ]){
            for(let i=0;i<n;i++){
                const u=i/(n-1);
                const px=x+dx*u,py=y+dy*u;
                const scale=size*(.89+.21*u);
                ctx.save();
                ctx.globalAlpha=.16+.63*palette.light;
                glow(px,py+scale*42,scale*88,'#ff4913b0');
                ctx.translate(px+scale*15,py+scale*78);
                ctx.scale(.34,1);
                glow(0,0,scale*76,'#ff481390');
                ctx.restore();
                lantern(px,py,scale,.038*Math.sin(t*1.6+px*.025),palette);
            }
        }
    }
    // Interleave distant bursts with larger foreground shells.
    const launches=[
        [185,190,4.6,0,1],
        [720,134,4.35,.17,.72],
        [425,225,4.8,.32,.9],
        [1020,123,4.5,.51,.62],
        [625,202,4.7,.68,.92],
        [302,113,4.25,.85,.64]
    ];
    function fireworks(t,slot) {
        const [cx,cy,period,offset,scale]=launches[slot];
        const cycle=t/period+offset;
        const seed=Math.floor(cycle)*7+slot+1;
        const age=cycle%1;
        if(age>.78) return;
        const x=cx+(random(seed)-.5)*147, y=cy+(random(seed+17)-.5)*108;
        const color=['#ffad48','#ff525e','#8addff','#ffdb7c'][seed%4];
        if(age<.18){
            const py=y+((x>900?310:450)-y)*(1-age/.18);
            glow(x,py,10,color);
            dot(x,py,2,'#fffac4');
            return;
        }
        const f=(age-.18)/.60;
        const radius=(1-Math.exp(-4*f))*(120+random(seed)*65)*scale;
        ctx.save();
        ctx.globalCompositeOperation='lighter';
        ctx.globalAlpha*=(1-f)*(1-f);
        glow(x,y,170*scale,color+'66');
        const sparks=new Path2D();
        ctx.beginPath();
        for(let i=0;i<105*scale;i++){
            const angle=i*2.4+seed;
            const size=.26+.74*Math.sqrt(random(i+seed));
            const dx=Math.cos(angle)*radius*size, dy=Math.sin(angle)*radius*size;
            const px=x+dx, py=y+dy+f*f*130;
            ctx.moveTo(px-dx*.16,py-dy*.16-24*f);
            ctx.lineTo(px,py);
            sparks.moveTo(px+2.3*scale,py);
            sparks.arc(px,py,2.3*scale,0,tau);
        }
        ctx.strokeStyle=color;
        ctx.lineWidth=1.9*scale;
        ctx.stroke();
        ctx.fillStyle='#fff8bf';
        ctx.fill(sparks);
        glow(x,700,128,color+'44');
        ctx.restore();
    }
    function updateOrnaments(t,phase) {
        ctx=paint;
        ctx.clearRect(1000,280,600,520);
        if(key===2)christmas(t,phase);
        else balconies(t,phase);
        gl.activeTexture(gl.TEXTURE1);
        gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);
        gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,true);
        gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,artwork);
        gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,false);
        gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,true);
        gl.activeTexture(gl.TEXTURE0);
    }
    let lastOrnaments=-1;
    return function draw(t,enabled,phase,u) {
        gl.uniform1i(u.ornaments,1);
        gl.uniform1i(u.festive,enabled);
        if(!enabled){
            if(layer.isConnected)layer.remove();
            lastOrnaments=-1;
            return;
        }
        // Only throttle the texture upload. Fireworks track every wallpaper frame.
        if(t<lastOrnaments || t-lastOrnaments>=.05){
            updateOrnaments(t,phase);
            lastOrnaments=t;
        }
        if(key===2)return;
        const night=phase[2];
        if(night<.01){
            if(layer.isConnected)layer.remove();
            return;
        }
        if(!layer.isConnected)host.appendChild(layer);
        if(layer.width!==innerWidth || layer.height!==innerHeight){
            layer.width=innerWidth;
            layer.height=innerHeight;
        }
        const scale=Math.max(layer.width/1600,layer.height/1000);
        ctx=sky;
        ctx.setTransform(scale,0,0,scale,(layer.width-1600*scale)/2,(layer.height-1000*scale)/2);
        ctx.clearRect(0,0,1600,1000);
        ctx.globalAlpha=night;
        for(let i=0;i<launches.length;i++)fireworks(t,i);
    };
}

function seasonState(host,key,gl) {
    const draw = decorations(host,key,gl);
    let mode=0, festival=0, lastCheck='', active=false;
    let phase=lighting(new Date(),0);
    return {
        configure(q){mode=q.period||0;festival=q.festival||0},
        update(time,u) {
            const stamp=Math.floor(Date.now()/1000)+'/'+mode+'/'+festival;
            if(stamp!==lastCheck){
                const date=new Date();
                phase=lighting(date,mode);
                active=holiday(key,date,festival);
                lastCheck=stamp;
            }
            draw(time,active,phase,u);
            return phase;
        }
    };
}
