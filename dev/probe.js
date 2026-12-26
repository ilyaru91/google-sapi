const {Engine,encodeRequest,encodeSpeaker}=require('../src/server/engine.js'),{capture}=require('./capture.js'),d=__dirname+'/../devdata/';
const ms=()=>performance.now();
const run=(e,v,t,r=1,p=1,stop=1e9)=>{const s=ms();let n=0,f=0,w=[],k=0,mx=0,q=ms();for(const c of e.speak(v,t,r,p)){mx=Math.max(mx,ms()-q);if(c.pcm){f=f||ms()-s;n+=c.pcm.length/2}w.push(...c.words);if(++k>=stop)break;q=ms()}return{first:f|0,total:ms()-s|0,audio:n/24|0,w,mx:mx|0}};
const show=(l,r)=>console.log(l,'first',r.first,'total',r.total,'audio',r.audio,'maxstep',r.mx);
(async()=>{
 let same=0,N=0;for(const[t,r,p]of[['Привет',1,1],['שלום '.repeat(60),1.7,1],['a'.repeat(130),.5,1]]){const[q]=await capture(t,{voiceName:'Google русский 1 (Natural)',lang:'ru-RU',rate:r,pitch:1+p*0});N++;same+=q===encodeRequest(t,r,1).toString('hex')}
 console.log('request bytes identical to Google JS:',same,'/',N);
 const e=new Engine(require('path').resolve(d,'engine'),require('path').resolve(d,'voices'));let t=ms();await e.load();console.log('load',ms()-t|0);
 const B='ru-ru-x-multi:dfc',N1='ru-ru-x-multi-seanet:dfc';
 for(const v of[B,N1,B,N1,'he-il-x-multi:hea',B,N1]){t=ms();e.select(v);console.log('select',v,ms()-t|0,'ms')}
 show('nat cold',run(e,N1,'Кнопка'));show('nat warm',run(e,N1,'Кнопка'));
 const ref=run(e,N1,'Кнопка').audio;
 let bad=0;t=ms();for(let i=0;i<150;i++){run(e,N1,'Сегодня хорошая погода, и мы пойдём гулять.',1,1,1+i%9);if(i%10==0&&Math.abs(run(e,N1,'Кнопка').audio-ref)>30)bad++}console.log('150 mid-word cancels, wrong afterwards:',bad,'avg ms',(ms()-t)/150|0);
 const r=run(e,N1,'Привет, мир! Это проверка слов.');console.log('words',JSON.stringify(r.w));show('words',r);
 const S='Сегодня хорошая погода, и мы пойдём гулять в парк. ';for(const k of[1,4,16])show('chars '+S.length*k,run(e,B,S.repeat(k)));
 for(const x of['','   ','...','😀','—','\u0000a','ё','1234567890','https://example.com/a?b=1','<b>&amp;'])try{show(JSON.stringify(x),run(e,B,x))}catch(z){console.log(JSON.stringify(x),'ERR',z.message)}
 for(const x of[.3,.5,3,6])show('rate '+x,run(e,N1,S,x));for(const x of[.5,2])show('pitch '+x,run(e,N1,S,1,x));
 const m=process.memoryUsage();console.log('rss',m.rss>>20);process.exit(0)})().catch(x=>{console.log(x);process.exit(1)});
