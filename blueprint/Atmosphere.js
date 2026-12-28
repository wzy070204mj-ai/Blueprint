(() => {
    const theme = location.pathname.split('/').pop().split('.')[0];
    if (!['index','rain','snow','orbit','earth','prairie','summits'].includes(theme)) return;
    let layer, ctx, last=0, time=0, next=0, frame=0, level=0;
    let weather=-1, paused=false, fps=60, speed=1;
    const particles=Array.from({length:400},()=>[Math.random(),Math.random(),Math.random()]);
    window.chrome.webview.addEventListener('message',({data:q})=>{
        if(q.w)return;
        fps=Math.min(60,q.fps);
        speed=q.speed/100;
        paused=q.pause;
        if(weather===q.weather)return;
        weather=q.weather;
        cancelAnimationFrame(frame);
        if(weather<0||weather===0){
            layer?.remove();
            return;
        }
        if(!layer){
            layer=document.createElement('canvas');
            layer.style.cssText='position:fixed;inset:0;width:100%;height:100%;pointer-events:none;z-index:3';
            ctx=layer.getContext('2d');
        }
        document.body.append(layer);
        frame=requestAnimationFrame(draw);
    });
    function draw(now){
        frame=requestAnimationFrame(draw);
        if(paused||now<next)return;
        const dt=Math.min(.08,(now-last)/1000);
        last=now;
        next=now+1000/fps-.6;
        time+=dt*speed;
        const w=Math.round(innerWidth),h=Math.round(innerHeight);
        if(w!==layer.width||h!==layer.height){layer.width=w;layer.height=h;}
        ctx.clearRect(0,0,w,h);
        const rain=weather>=51&&weather<70||weather>=80&&weather<=82||weather>=95;
        const snow=weather>=70&&weather<80||weather===85||weather===86;
        const fog=weather===45||weather===48;
        const storm=weather>=95;
        const sky=theme==='earth'||theme==='orbit';
        const amount=storm?.16:rain||snow?.095:weather===3?.075:.035;
        ctx.fillStyle='rgba(19,32,56,'+amount+')';
        ctx.fillRect(0,0,w,h);
        if(sky)return;
        if(fog||weather<=3){
            const x=(.5+.38*Math.sin(time*.12))*w;
            const mist=ctx.createRadialGradient(x,h*.46,0,x,h*.46,w*.68);
            mist.addColorStop(0,fog?'#c6d4eb54':'#c5d6ed12');
            mist.addColorStop(1,'#c5d6ed00');
            ctx.fillStyle=mist;
            ctx.fillRect(0,0,w,h);
            return;
        }
        if(storm){
            const flash=Math.max(0,1-Math.abs(time%13-5.4)*6);
            if(flash>0){
                ctx.fillStyle='rgba(196,218,255,'+flash*.13+')';
                ctx.fillRect(0,0,w,h);
            }
        }
        const count=storm?390:rain?240:snow?145:0;
        ctx.beginPath();
        for(let i=0;i<count;i++){
            const [a,b,z]=particles[i];
            const y=(b+time*(snow?.08:.55)*(z+.55))%1*h;
            const x=(a+time*(snow?.023:.047)+Math.sin(time*.9+i)*.009)%1*w;
            if(snow){
                ctx.moveTo(x+z*1.8,y);
                ctx.arc(x,y,.5+z*1.3,0,6.283);
            }else{
                ctx.moveTo(x,y);
                ctx.lineTo(x+1.5+z*2,y+7+z*10);
            }
        }
        if(snow){ctx.fillStyle='#E7F3FF8A';ctx.fill();}
        else{ctx.strokeStyle='#C3DFFF49';ctx.lineWidth=1;ctx.stroke();}
    }
})();
