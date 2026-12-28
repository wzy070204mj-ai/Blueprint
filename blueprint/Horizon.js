const canvas=document.querySelector('canvas');
const gl=canvas.getContext('webgl2',{alpha:false,antialias:false,depth:false});
const send=msg=>window.chrome?.webview?.postMessage(msg);
const config={fps:60,speed:100,period:0,region:0,pause:false};
const pointer=[0,0];
let lastMove=0;

window.chrome?.webview?.addEventListener('message',({data})=>{
    if(data.w){
        pointer[0]=data.x/data.w-.5;
        pointer[1]=.5-data.y/data.h;
        lastMove=performance.now();
        return;
    }
    if(config.hue!==data.hue)canvas.style.filter=data.hue?'hue-rotate('+data.hue+'deg)':'none';
    Object.assign(config,data);
});

function shader(kind,source){
    const sh=gl.createShader(kind);
    gl.shaderSource(sh,source);
    gl.compileShader(sh);
    if(!gl.getShaderParameter(sh,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(sh));
    return sh;
}

async function start(){
    if(!gl)throw Error('WebGL 2 unavailable');
    const program=gl.createProgram();
    gl.attachShader(program,shader(gl.VERTEX_SHADER,`#version 300 es
    void main(){
        vec2 xy=vec2((gl_VertexID<<1)&2,gl_VertexID&2);
        gl_Position=vec4(xy*2.-1.,0.,1.);
    }`));
    gl.attachShader(program,shader(gl.FRAGMENT_SHADER,document.querySelector('#fragment').textContent));
    gl.linkProgram(program);
    if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(program));
    gl.useProgram(program);
    const u={};
    for(const name of ['t','screen','aim','phase','mouse'])u[name]=gl.getUniformLocation(program,name);
    const maps=document.querySelectorAll('img');
    await Promise.all(Array.from(maps,async(img,i)=>{
        await img.decode();
        gl.activeTexture(gl.TEXTURE0+i);
        gl.bindTexture(gl.TEXTURE_2D,gl.createTexture());
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,maps.length===1?gl.CLAMP_TO_EDGE:gl.REPEAT);
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);
        gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,img);
        if(gl.getError()!==gl.NO_ERROR)throw Error('Texture upload failed '+img.id);
        gl.uniform1i(gl.getUniformLocation(program,img.id),i);
    }));
    const regions=[[117,-1],[12,16],[-85,-18]];
    let begin=performance.now(),last=0,next=0,t=0,frames=0;
    let lon,lat,x=0,y=0;
    function draw(now){
        requestAnimationFrame(draw);
        if(config.pause){last=next=frames=0;begin=now;return}
        if(now+.4<next)return;
        const dt=last?Math.min(.1,(now-last)/1000):0;
        last=now;
        const step=1000/config.fps;
        next=now-next>step*1.25?now+step:next+step;
        t+=dt*config.speed/100;
        const scale=Math.min(devicePixelRatio,2560/innerWidth,1600/innerHeight);
        const width=Math.round(innerWidth*scale),height=Math.round(innerHeight*scale);
        if(canvas.width!==width||canvas.height!==height){
            canvas.width=width;
            canvas.height=height;
            gl.viewport(0,0,width,height);
        }
        const [targetLon,targetLat]=regions[config.region]||regions[0];
        if(lon===undefined){lon=targetLon;lat=targetLat}
        const ease=1-Math.exp(-dt*4);
        const delta=targetLon-lon;
        lon+=(delta-360*Math.round(delta/360))*ease;
        lat+=(targetLat-lat)*ease;
        if(now-lastMove>2800)pointer.fill(0);
        x+=(pointer[0]-x)*ease;
        y+=(pointer[1]-y)*ease;
        gl.uniform2f(u.mouse,x,y);
        gl.uniform2f(u.aim,lon*Math.PI/180,lat*Math.PI/180);
        gl.uniform2f(u.screen,width,height);
        gl.uniform3fv(u.phase,lighting(new Date(),config.period));
        gl.uniform1f(u.t,t);
        gl.drawArrays(gl.TRIANGLES,0,3);
        frames++;
        if(now-begin>2000){
            send(document.title+'   '+(frames*1000/(now-begin)).toFixed(1)+' FPS   '+width+'×'+height);
            begin=now;
            frames=0;
        }
    }
    requestAnimationFrame(draw);
}
start().catch(error=>send(String(error)));
