const fs=require("fs"),path=require("path")
const harness=fs.readFileSync("check.cjs","utf8").split("new Function(script")[0]
const automatic=new Function("require",harness+"return new Function(script+';return automatic')()")(require)
for(let type=1;type<=3;type++){
 const lut=fs.readFileSync(path.join(process.argv[2],"lut"+type+".bin"))
 const f=automatic(type,35),src=new Uint8ClampedArray(4),dst=new Uint8ClampedArray(4)
 let i=0,changed=0,peak=0
 for(let b=0;b<=64;b++)for(let g=0;g<=64;g++)for(let r=0;r<=64;r++){
  src[0]=r*255/64;src[1]=g*255/64;src[2]=b*255/64;f(src,dst,0);dst[3]=255
  for(const value of dst){let delta=Math.abs(lut[i++]-value);peak=Math.max(peak,delta);if(delta)changed++}
 }
 console.log({type,changed,peak})
 if(peak!==0||i!==lut.length)process.exitCode=1
}
