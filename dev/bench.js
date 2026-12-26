const {capture}=require('./capture.js'),fs=require('fs'),path=require('path'),d=path.resolve(__dirname,'../devdata')+'/';
const ms=()=>performance.now();
(async()=>{
 const T0=ms();const load=require(d+'engine/bindings_main.js');const M=await load({print(){},printErr(){}});console.log('module ready ms',ms()-T0|0);
 const cat=JSON.parse(fs.readFileSync(d+'engine/voices.json','utf8'));
 const put=b=>{const p=M._malloc(b.length);M.HEAPU8.set(b,p);return p},str=s=>put(Buffer.from(s+'\0'));
 M.FS.mkdir('/voices');
 const inst=id=>{const v=cat.find(x=>x.id===id),t=ms(),dir='/voices/'+v.fileId;M.FS.mkdir(dir);const b=fs.readFileSync(d+'voices/'+id+'.zvoice');const p=put(b),q=str(dir);const r=M._GoogleTtsInstallVoice(q,p,b.length);M._free(p);M._free(q);console.log('install',id,r,ms()-t|0,'ms');return dir};
 const base=inst('ru-ru-x-multi'),nat=inst('ru-ru-x-multi-seanet');
 const varint=(b,i)=>{let r=0,s=1,c;do{c=b[i++];r+=(c&127)*s;s*=128}while(c>127);return[r,i]};
 const audio=b=>{let i=0,out=null;while(i<b.length){let t;[t,i]=varint(b,i);const w=t&7,f=t>>>3;if(w===2){let n;[n,i]=varint(b,i);if(f===4)out=sub(b.subarray(i,i+n));i+=n}else if(w===0)[,i]=varint(b,i);else i+=w===1?8:4}return out};
 const sub=b=>{let i=0,o={n:0};while(i<b.length){let t;[t,i]=varint(b,i);if((t&7)===2){let n;[n,i]=varint(b,i);if(t>>>3===1)o.pcm=Buffer.from(b.subarray(i,i+n));i+=n}else if((t&7)===0){let v;[v,i]=varint(b,i);if(t>>>3===2)o.rate=v}else i+=(t&7)===1?8:4}return o};
 let cur;
 async function say(dir,name,text,rate,save){const[q,v]=(await capture(text,{voiceName:name,lang:'ru-RU',rate,pitch:1})).map(h=>Buffer.from(h,'hex'));
  let t=ms();if(cur!==dir){const a=str(dir+'/pipeline.pb'),b=str(dir);const r=M._GoogleTtsInit(a,b);console.log('  pipeline init',r,ms()-t|0,'ms');cur=dir}
  t=ms();const a=put(q),b=put(v);const ok=M._GoogleTtsInitBuffered(a,b,q.length,v.length);M._free(a);M._free(b);const ti=ms()-t;
  let first=0,n=0,k=0,peak=0,maxStep=0,parts=[];for(;;){const s=ms(),r=M._GoogleTtsReadBuffered();maxStep=Math.max(maxStep,ms()-s);const o=audio(M.HEAPU8.slice(M._GoogleTtsGetEventBufferPtr(),M._GoogleTtsGetEventBufferPtr()+M._GoogleTtsGetEventBufferLen()));
   if(o&&o.pcm){if(!first)first=ms()-t;n+=o.pcm.length/2;k++;parts.push(o.pcm)}if(r<=0){if(r<0)console.log('ERR');break}}
  M._GoogleTtsFinalizeBuffered();const tot=ms()-t;const all=Buffer.concat(parts);for(let i=0;i<all.length;i+=2)peak=Math.max(peak,Math.abs(all.readInt16LE(i)));
  let lead=0;while(lead<all.length/2&&Math.abs(all.readInt16LE(lead*2))<200)lead++;
  console.log(`  ${name} r${rate} "${text.slice(0,18)}" ok=${ok} initbuf=${ti|0} first=${first.toFixed(0)}ms total=${tot|0}ms audio=${(n/24).toFixed(0)}ms RTFx=${(n/24/tot).toFixed(1)} chunks=${k} maxstep=${maxStep|0} leadSilence=${(lead/24)|0}ms peak=${peak}`);
  if(save){const h=Buffer.alloc(44);h.write('RIFF');h.writeUInt32LE(36+all.length,4);h.write('WAVEfmt ',8);h.writeUInt32LE(16,16);h.writeUInt16LE(1,20);h.writeUInt16LE(1,22);h.writeUInt32LE(24000,24);h.writeUInt32LE(48000,28);h.writeUInt16LE(2,32);h.writeUInt16LE(16,34);h.write('data',36);h.writeUInt32LE(all.length,40);fs.writeFileSync(save,Buffer.concat([h,all]))}}
 const L='Сегодня хорошая погода, и мы пойдём гулять в парк, а потом зайдём в магазин за хлебом и молоком.';
 for(const[dir,name]of[[nat,'Google русский 1 (Natural)'],[base,'Chrome OS русский 1']]){for(let i=0;i<3;i++)await say(dir,name,'Кнопка',1);await say(dir,name,L,1,d+(dir===nat?'nat':'base')+'.wav');await say(dir,name,L,1);await say(dir,name,L,2);await say(dir,name,L,4)}
 const m=process.memoryUsage();console.log('RSS MB',m.rss>>20,'total startup+all ms',ms()-T0|0);process.exit(0)
})();
