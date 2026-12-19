const fs=require('fs'),read=f=>fs.readFileSync(f,'utf8')
const script=read('색 사이.html').split('<script>')[1].split('</script>')[0]
const test="\ntry{\nfunction assert(ok){if(!ok)throw Error('failed '+n);n++}\nlet n=1\nassert(original.data.every((v,i)=>filtered.data[i]===v))\nlet base=colors([]);current().strength=40;render()\nassert(colors(list)[0]!==base[0]);assert(filtered.data[0]===original.data[0])\n$('before').click();assert(ctx.getImageData(0,0,900,490).data.every((v,i)=>original.data[i]===v))\n$('after').click();$('test').click()\nfor(let j=0;j<50&&$('quiz').open;j++)answer(level>=15?odd:-1)\nassert(current().strength===15)\n$('add').click();assert(list.length===2);$('remove').click();assert(current().strength===15)\n$('test').click();for(let j=0;j<5;j++)answer(odd);assert(current().strength===0)\n$('test').click();for(let j=0;j<40&&$('quiz').open;j++)answer(-1);assert(!$('quiz').open&&current().strength===0)\ndocument.title='PASS '+(n-1)\n}catch(e){document.title=e.message}\n"
const pixels=new Uint8ClampedArray([40,57,66,255,174,99,72,255,132,128,71,255])
let buffer=pixels
const ctx=new Proxy({getImageData:()=>({data:buffer.slice()}),putImageData:o=>buffer=o.data},{get:(t,k)=>t[k]||(()=>{})})
class Element{appendChild(){}setAttribute(){}constructor(){this.style={};this.children=[{style:{}},{style:{}}]}getContext(){return ctx}click(){this.onclick()}showModal(){this.open=true}close(){this.open=false}replaceChildren(){}}
const els={},document={getElementById:id=>els[id]??=new Element(),createElement:()=>new Element()}
Object.assign(global,{document,Option:Element,Path2D:Element,ImageData:class{constructor(data){this.data=data}},onkeydown:null,onkeyup:null,onblur:null,cancelAnimationFrame:()=>{},requestAnimationFrame:f=>f()})
new Function(script+'\n'+`
function ensure(v){if(!v)throw Error('preset check failed')}
ensure(preset===2)
const realPlate=dotPlate
let dots=0
const plateCtx={measureText:()=>({actualBoundingBoxAscent:240,actualBoundingBoxDescent:0}),getImageData:()=>({data:new Uint8ClampedArray(480*480*4)}),fillText(){},clearRect(){},beginPath(){},arc(){dots++},fill(){}}
$('plate').getContext=()=>plateCtx
realPlate({type:2,id:1,flip:1,level:50,digit:7});ensure(dots>700)
dotPlate=()=>{}
function mockFit(rule){
 startFit();let guard=0
 while(runFit&&++guard<40){let q=runFit.queue[runFit.at];plateAnswer(rule(q,runFit.stage)?q.digit:-1)}
 ensure(guard<=34&&!$('plateBox').open)
}
for(let t=1;t<=3;t++){
 for(const power of [50,100]){
  mockFit(q=>q.type!==t||q.level>=power)
  ensure(preset===t&&amount===power)
  $('fitUndo').click();ensure(preset===2&&amount===35)
 }
}
for(const startMode of [0,1,2,3]){
 choose(startMode);mockFit(()=>true);render()
 ensure(amount===0&&preset!==0&&filtered.data.every((v,i)=>v===original.data[i]))
 ensure($('fitResult').textContent.includes('필터 꺼짐')&&$('actual').textContent.includes('보정 꺼짐'))
 $('fitUndo').click();ensure(preset===startMode&&amount===35)
}
choose(2)
console.log('PASS all correct disables filter and restores previous mode')
for(const rule of [q=>q.type!==1||q.id!==0,()=>false,q=>q.type===0,q=>q.type!==2,(q,stage)=>q.type!==2||(stage===1&&q.level>0)]){
 mockFit(rule);ensure(preset===2&&amount===35&&priorFit===null)
}
startFit();plateAnswer(-1);$('plateCancel').click();ensure(runFit===null&&preset===2&&amount===35)
dotPlate=realPlate
console.log('PASS plate routing, strength selection, undo, inconclusive and cancellation',dots)
for(let t=1;t<=3;t++){
 choose(t);beginAB();ensure($('trial').open)
 for(let i=0;i<6;i++)for(let k=0;k<2;k++)ensure(ab.deck.filter(q=>q.idx===i&&q.side===k).length===2)
 for(let i=0;i<24;i++){let q=ab.deck[i];respondAB(q.side?q.odd:-1)}
 ensure(ab.scores[1]===12&&ab.miss[0]===12&&!$('trial').open)
 console.log(t,ab.changed)
}
amount=0;beginAB();ensure(!$('trial').open);amount=35;choose(2)
let variants=new Set()
for(let t=1;t<=3;t++){
 $('preset'+t).click();render();ensure($('manualPanel').hidden)

 let v=new Uint8ClampedArray(256*4);let fn=automatic(t,100,256)
 for(let i=0;i<256;i++)v.fill(i,i*4,i*4+4)
 let o=v.slice();for(let i=0;i<256;i++)fn(v,o,i*4)
 ensure(v.every((x,i)=>x===o[i]))
 let grid=[]
 for(let r=30;r<=230;r+=40)for(let g=30;g<=230;g+=40)for(let b=30;b<=230;b+=40)grid.push(r,g,b,255)
 let src=new Uint8ClampedArray(grid),out=src.slice(),run=automatic(t,100,6)
 for(let i=0;i<src.length;i+=4)run(src,out,i)
 ensure(out.some((x,i)=>x!==src[i]))
 variants.add(out.join(','))
 let flat=new Uint8ClampedArray(Array(40).fill([160,160,160,255]).flat()),copy=flat.slice()
 for(let i=0;i<flat.length;i+=4)fn(flat,copy,i)
 ensure(flat.every((x,i)=>x===copy[i]))
 $('amount').value=0;$('amount').oninput();render();ensure(filtered.data.every((v,i)=>v===original.data[i]))
 $('amount').value=35;$('amount').oninput()
}
ensure(variants.size===3)
ensure(model.length===33)
for(let type=1;type<=3;type++){
 let input=new Uint8ClampedArray([60,170,70,255,255,0,0,255,0,0,255,255])
 let id=simulate({data:input},model[(type-1)*11]).data
 ensure(id.every((x,i)=>x===input[i]))
 let result=simulate({data:input},model[(type-1)*11+7]).data
 ensure(result.some((x,i)=>x!==input[i]))
}
let srcGreen=new Uint8ClampedArray([45,155,55,255,40,90,190,255]),dstGreen=srcGreen.slice()
let fnGreen=automatic(2,35)
fnGreen(srcGreen,dstGreen,0);fnGreen(srcGreen,dstGreen,4)
ensure(dstGreen.slice(0,3).some((v,i)=>v!==srcGreen[i])&&dstGreen.slice(4).every((x,i)=>x===srcGreen[i+4]))

for(let type=1;type<=3;type++){
 let clear=defaults();clear.cuts.forEach(c=>c[2]=0)
 const identity=solve(type,clear).matrix
 ensure(identity.every((x,i)=>Math.abs(x-+(i%4===0))<1e-10))
 for(let shift of [0,12,19]){
 const {matrix:m,A,F}=solve(type,{...defaults(),shift})
 for(let i=0;i<3;i++){
 ensure(Math.abs(m[3*i]+m[3*i+1]+m[3*i+2]-1)<1e-8)
 for(let j=0;j<3;j++){
 let grad=.012*(m[i*3+j]-+(i===j))
 for(let k=0;k<3;k++)grad+=A[3*k+i]*(A[3*k]*m[j]+A[3*k+1]*m[j+3]+A[3*k+2]*m[j+6]-F[3*k+j])
 ensure(Math.abs(grad)<1e-9)
 }
 }
 }
}
ensure(Math.abs(transmission(560,[[560,32,85]])-.15)<1e-9)
console.log('Spectral solver, simulation, green-band checks OK',dstGreen)

choose(0);render()
console.log('Presets OK')
`+test)()
console.log(document.title)
if(document.title!=='PASS 9')process.exit(1)
