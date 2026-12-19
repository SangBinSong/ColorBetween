;(()=>{
const send=text=>window.chrome.webview.postMessage(text)
const bar=document.createElement('div')
bar.id='dock'
bar.innerHTML=`<div class="spread"><div><div id="desktopState" role="status">연결 중</div><small>전환 단축키　Ctrl + Alt + F8</small></div>
<div class="row"><label for="screen">적용 화면</label><select id="screen"><option value="-1">모든 모니터</option></select>
<button id="desktopTest">10초 미리보기</button>
<button id="desktopOn">저장하고 적용</button><button id="desktopOff">해제</button></div></div>`
document.body.appendChild(bar)
$('hostHelp').innerHTML=`<h3>3. Windows에 적용하기</h3><p>모니터를 선택하고 10초 동안 미리 보세요. ‘저장하고 적용’을 누르면 설정 창이 숨겨집니다. Ctrl + Alt + F8을 누르면 끄거나 다시 켤 수 있습니다.</p><p>트레이 아이콘을 두 번 누르면 설정으로 돌아오며 필터가 꺼집니다. 5초간 새 프레임이 없어도 자동 해제됩니다.</p><small>SDR 실험용입니다. 캡처 테두리가 표시될 수 있습니다. HDR, 보호 영상과 독점 전체 화면 게임에서는 사용을 피하세요.</small><button id="desktopExit">앱 완전히 종료</button>`
document.querySelector('footer').textContent='설정 중에는 Windows 보정이 꺼집니다. 적용하기 전에 SDR 모니터에서 미리 보세요.'
const settings=()=>JSON.stringify({version:3,list,preset,amount,opt,severity})
const signature=()=>settings()+'@'+$('screen').value
let last='',loading=false
function submit(mode){
 const isOn=preset?amount>0:list.some(p=>p.strength>0)
 if(!isOn)mode=0
 const fn=preset?automatic(preset,amount):compile(list)
 const data=new Uint8ClampedArray(65**3*4),src=new Uint8ClampedArray(4),dst=new Uint8ClampedArray(4)
 let i=0
 for(let b=0;b<=64;b++)for(let g=0;g<=64;g++)for(let r=0;r<=64;r++){
  src[0]=r*255/64;src[1]=g*255/64;src[2]=b*255/64
  fn(src,dst,0);data[i++]=dst[0];data[i++]=dst[1];data[i++]=dst[2];data[i++]=255
 }
 let bytes=''
 for(i=0;i<data.length;i+=16384)bytes+=String.fromCharCode(...data.subarray(i,i+16384))
 const desc=preset?fitNames[preset]+' '+amount+'%':'직접 설정'
 last=signature()
 send(['apply',mode,$('screen').value,desc,settings(),btoa(bytes)].join('|'))
}
$('desktopTest').onclick=()=>submit(1)
$('desktopOn').onclick=()=>submit(2)
$('desktopOff').onclick=()=>send('off')
$('desktopExit').onclick=()=>send('exit')
function invalidate(){if(!loading&&last&&last!==signature()){last='';send('clear')}}
$('screen').onchange=invalidate
function actions(){
 const active=preset?amount>0:list.some(p=>p.strength>0)
 $('desktopTest').disabled=!active
 $('desktopOn').textContent=active?'저장하고 적용':'보정 끄고 저장'
}
actions()
const oldSync=sync
sync=function(msg){oldSync(msg);actions();invalidate()}
const finish=finishFit
finishFit=function(msg,apply){finish(msg,apply);if(apply&&amount===0)submit(0)}
window.chrome.webview.addEventListener('message',async e=>{
 const [cmd,...args]=e.data.split('|')
 if(cmd==='status')$('desktopState').textContent=args.join('|')
 if(cmd==='monitors'){
  $('screen').replaceChildren(new Option('모든 모니터','-1'))
  args.forEach((name,i)=>$('screen').add(new Option(name,i)))
 }
 if(cmd==='load'){
  loading=true
  try{await $('profile').onchange({target:{files:[new File([args.join('|')],'profile.json')]}})}finally{loading=false}
 }
 if(cmd==='layout'){document.querySelector('nav [data-page='+args[0]+']').click()}
 if(cmd==='smoke'){
  await $('photo0').children[0].decode()
  await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)))
  submit(1)
 }
})
send('ready')
})()
