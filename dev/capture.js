// Runs Google's own JS with a stub module and records the request bytes it would send.
const fs=require('fs'),vm=require('vm'),dir=__dirname+'/../devdata/engine/';
const heap=new Uint8Array(1<<20);let top=16,reqs=[];
const mod={HEAPU8:heap,_malloc:n=>{const p=top;top+=n+8;if(top>9e5)top=16;return p},_free(){},_GoogleTtsInit:()=>1,_GoogleTtsFinalizeBuffered(){},
 _GoogleTtsInitBuffered:(a,b,n,m)=>{reqs.push([Buffer.from(heap.slice(a,a+n)).toString('hex'),Buffer.from(heap.slice(b,b+m)).toString('hex')]);return 0},
 FS:{stat:()=>({}),mkdir(){},mount(){},syncfs:(a,b)=>b(null)},IDBFS:{}};
class AC{constructor(){this.audioWorklet={addModule:async()=>{}}}createGain(){return{gain:{},connect(){}}}async resume(){}async suspend(){}}
const g={console:{error(){},log(){}},setTimeout,clearTimeout,TextEncoder,TextDecoder,Uint8Array,Float32Array,Int16Array,AudioContext:AC,
 AudioWorkletNode:class{constructor(){this.port={postMessage(){}}}connect(){}disconnect(){}},loadWasmTtsBindings:async()=>mod,
 fetch:async()=>({ok:true,json:async()=>JSON.parse(fs.readFileSync(dir+'voices.json','utf8'))}),chrome:{runtime:{onMessage:{addListener(){}},sendMessage(){}}}};
g.window=g;g.self=g;g.globalThis=g;vm.createContext(g);vm.runInContext(fs.readFileSync(dir+'offscreen_compiled.js','utf8'),g);
exports.capture=async(text,o)=>{const e=g.Yh;reqs=[];try{await e.onSpeak(text,o)}catch(x){if(!reqs.length)throw x}return reqs[0]};
if(require.main===module)(async()=>{for(const [r,p] of [[1,1],[1.5,1],[1,1.2]])console.log(r,p,await exports.capture('Привет',{voiceName:'Google русский 1 (Natural)',lang:'ru-RU',rate:r,pitch:p}))})();
