import {useEffect,useMemo,useRef,useState} from 'react'
import {ArrowRight,Camera,ChevronRight,Copy,FileImage,KeyRound,LoaderCircle,Network,QrCode,RefreshCw,ScanLine,ShieldCheck,Usb,Wifi,X} from 'lucide-react'
import qrcode from 'qrcode-generator'
import jsQR from 'jsqr'
import {Button,Dot,ErrorBox,IconButton,ProgressLine,Sheet} from './Shared'
import {copy,send,uid,usePackets,type Invite,type PC} from './link'

function Matrix({value,label='Mã QR ghép Umi Link'}:{value:string;label?:string}){
 const {path,size}=useMemo(()=>{
  const matrix=qrcode(0,'M')
  matrix.addData(value,'Byte');matrix.make()
  const n=matrix.getModuleCount()
  let path=''
  for(let y=0;y<n;y++)for(let x=0;x<n;x++)if(matrix.isDark(y,x))path+='M'+(x+4)+' '+(y+4)+'h1v1h-1z'
  return {path,size:n+8}
 },[value])
 return <svg className="invite-qr" role="img" aria-label={label} viewBox={'0 0 '+size+' '+size} shapeRendering="crispEdges">
   <rect width={size} height={size} fill="#fff"/><path fill="#0d1025" d={path}/>
 </svg>
}
// This public download is independent of the PC, its network and its pairing state.
const androidApk='https://github.com/TDUmii/UmiLink/releases/latest/download/UmiLink.apk'
export function AndroidDownload({close,pair}:{close:()=>void;pair?:()=>void}){
 return <Sheet title="Tải Umi Link cho Android" icon={<QrCode/>} close={close}>
  <div className="android-download">
   <p>Dùng camera điện thoại quét mã để tải APK mới nhất.</p>
   <Matrix value={androidApk} label="Mã QR tải Umi Link cho Android"/>
   <div className="apk-source">https://github.com/TDUmii/UmiLink</div>
   <div className="sheet-buttons">
    <Button onClick={()=>copy(androidApk)}><Copy/>Sao chép link</Button>
    {pair&&<Button className="primary" onClick={pair}>Bắt đầu ghép<ArrowRight/></Button>}
   </div>
  </div>
 </Sheet>
}
export function PhoneInvite({offer,close}:{offer:Invite;close:()=>void}){
 const [time,setTime]=useState(Math.max(0,Math.ceil(offer.remaining/1000)))
 const until=useRef(performance.now()+offer.remaining)
 useEffect(()=>{
  until.current=performance.now()+offer.remaining
  const update=()=>setTime(Math.max(0,Math.ceil((until.current-performance.now())/1000)))
  update();const timer=setInterval(update,400);return()=>clearInterval(timer)
 },[offer.code,offer.remaining])
 return <Sheet title="Ghép với máy tính" close={close} icon={<QrCode/>}>
  <div className="phone-invite">
   <p>Trên PC, chọn <b>Ghép thiết bị</b> rồi quét QR hoặc nhập 6 số bên dưới.</p>
   {time>0?<><Matrix value={offer.qr}/><div className="six-digits" aria-label="Mã ghép thiết bị">{offer.code.slice(0,3)} {offer.code.slice(3)}</div></>:<h3>Mã đã hết hạn</h3>}
   <div className="invite-expiry"><span><Dot on={time>0}/>{time>0?'Còn '+Math.floor(time/60)+':'+String(time%60).padStart(2,'0'):'Đã hết hạn'}</span>
    <button type="button" onClick={()=>send('invitation')}><RefreshCw/>Tạo mã mới</button></div>
   <div className="privacy-note"><ShieldCheck/>Chỉ xác nhận khi hai mã kiểm tra trùng nhau.</div>
  </div>
 </Sheet>
}
function decode(source:CanvasImageSource,w:number,h:number,canvas:HTMLCanvasElement,photo=false){
 const scale=Math.min(1,(photo?1800:840)/Math.max(w,h))
 const width=Math.floor(w*scale),height=Math.floor(h*scale)
 if(width<40||height<40)return ''
 canvas.width=width;canvas.height=height
 const ctx=canvas.getContext('2d',{willReadFrequently:true})
 if(!ctx)return ''
 ctx.drawImage(source,0,0,width,height)
 const pixels=ctx.getImageData(0,0,width,height)
 const result=jsQR(pixels.data,width,height,{inversionAttempts:'dontInvert'})
 ctx.clearRect(0,0,width,height)
 return result?.data||''
}
function Scanner({onCode,disabled}:{onCode:(qr:string)=>void;disabled:boolean}){
 const video=useRef<HTMLVideoElement>(null),input=useRef<HTMLInputElement>(null)
 const session=useRef(0),stream=useRef<MediaStream|null>(null)
 const [error,warn]=useState(''),[active,camera]=useState(false),[loading,begin]=useState(false)
 const [devices,options]=useState<MediaDeviceInfo[]>([]),[selected,select]=useState('')
 const timer=useRef(0),expiry=useRef(0)
 function stop(){
  session.current++;clearTimeout(timer.current);clearTimeout(expiry.current)
  const media=stream.current;stream.current=null
  media?.getTracks().forEach(track=>track.stop())
  if(video.current)video.current.srcObject=null
  camera(false);begin(false)
 }
 useEffect(()=>{
  const visibility=()=>{if(document.hidden)stop()}
  document.addEventListener('visibilitychange',visibility)
  return()=>{document.removeEventListener('visibilitychange',visibility);stop()}
 },[])
 usePackets(p=>{if(p.kind==='stopCamera')stop()})
 useEffect(()=>{if(disabled)stop()},[disabled])
 function accept(qr:string){
  stop()
  if(qr.length>128||!/^UMILINK2\|[0-9.]{7,15}\|[A-F0-9]{64}\|[0-9]{13}$/.test(qr)){
   warn('Ảnh không có mã ghép Umi Link hợp lệ.');return
  }
  warn('');onCode(qr)
 }
 async function open(device=''){
  stop();warn('');begin(true)
  const id=session.current
  let media:MediaStream|undefined
  try{
   if(!navigator.mediaDevices?.getUserMedia)throw new Error()
   media=await navigator.mediaDevices.getUserMedia({audio:false,video:{width:{ideal:1280},height:{ideal:720},...(device?{deviceId:{exact:device}}:{})}})
   if(id!==session.current||!video.current){media.getTracks().forEach(t=>t.stop());return}
   stream.current=media
   const track=media.getVideoTracks()[0]
   select(track.getSettings().deviceId||'')
   track.onended=()=>{if(id===session.current){stop();warn('Camera đã dừng.')}}
   video.current.srcObject=media;await video.current.play()
   if(id!==session.current)return
   camera(true);begin(false)
   void navigator.mediaDevices.enumerateDevices().then(items=>{if(id===session.current)options(items.filter(d=>d.kind==='videoinput'))}).catch(()=>{})
   expiry.current=window.setTimeout(()=>{if(id===session.current){stop();warn('Hết giờ quét. Bấm Bật camera để thử lại.')}},90000)
   const canvas=document.createElement('canvas')
   function read(){
    if(id!==session.current||!video.current)return
    const v=video.current
    if(v.readyState>=2&&v.videoWidth){
     try{const code=decode(v,v.videoWidth,v.videoHeight,canvas);if(code){accept(code);return}}catch{stop();warn('Không đọc được camera. Dùng ảnh QR hoặc mã 6 số.');return}
    }
    timer.current=window.setTimeout(read,170)
   }
   read()
  }catch{
   media?.getTracks().forEach(t=>t.stop())
   if(id===session.current){stop();warn('Không mở được camera. Kiểm tra quyền camera Windows hoặc chọn ảnh QR.')}
  }
 }
 async function photo(file?:File){
  stop();warn('')
  if(!file)return
  if(!/^image\/(png|jpeg|webp)$/.test(file.type)||file.size>10*1024*1024){warn('Chọn ảnh PNG, JPG hoặc WebP dưới 10 MB.');return}
  const id=session.current;begin(true)
  try{
   const bitmap=await createImageBitmap(file)
   try{if(id===session.current)accept(decode(bitmap,bitmap.width,bitmap.height,document.createElement('canvas'),true))}
   finally{bitmap.close()}
  }catch{if(id===session.current){stop();warn('Không mở được ảnh QR.')}}
 }
 return <div className="scanner">
  <div className={'scanner-view'+(active?' live':'')}>
   <video ref={video} muted playsInline/>
   {active?<><div className="finder"/><IconButton label="Tắt camera" onClick={stop}><X/></IconButton></>:loading?<LoaderCircle className="spin"/>:<><ScanLine/><Button className="primary" onClick={()=>open(selected)} disabled={disabled}><Camera/>Bật camera</Button></>}
  </div>
  {active&&devices.length>1&&<select className="field" aria-label="Chọn camera" value={selected} onChange={e=>void open(e.currentTarget.value)}>
   {devices.map((device,i)=><option key={device.deviceId} value={device.deviceId}>{device.label||'Camera '+(i+1)}</option>)}</select>}
  <input type="file" hidden accept="image/png,image/jpeg,image/webp" ref={input} onChange={e=>{const file=e.target.files?.[0];e.target.value='';void photo(file)}}/>
  <button type="button" className="text-link load-qr" disabled={disabled||loading} onClick={()=>{stop();input.current?.click()}}><FileImage/>Chọn ảnh QR</button>
  {error&&<ErrorBox text={error}/>}
 </div>
}
export function PairComputer({pc,close,usb,ip}:{pc:PC;close:()=>void;usb:()=>void;ip:()=>void}){
 const [method,select]=useState<'digits'|'qr'>('digits')
 const [digits,change]=useState(''),[busy,request]=useState(''),[error,warn]=useState('')
 const enabled=pc.lan&&!pc.paused&&!!pc.network.addresses.length
 const [now,tick]=useState(Date.now())
 const open=pc.network.until>now
 const current=useRef('');const timer=useRef(0)
 const joined=useRef(new Map(pc.network.links.map(d=>[d.kid,d.via])))
 function cancel(){
  if(current.current)send('pairCancel')
  current.current='';request('');clearTimeout(timer.current)
 }
 useEffect(()=>{const t=setInterval(()=>tick(Date.now()),1000);return()=>{clearInterval(t);clearTimeout(timer.current);if(current.current)send('pairCancel')}},[])
 usePackets(m=>{
  if(m.kind==='local'&&current.current&&m.network?.links?.some((l:{via:string;kid:string})=>joined.current.get(l.kid)!==l.via)){
   current.current='';clearTimeout(timer.current);close()
  }
  if(m.kind==='pairResult'&&m.rid===current.current&&m.message){warn(m.message);cancel()}
 })
 function find(qr?:string){
  if(busy||!enabled)return
  warn('')
  const rid=uid();current.current=rid;request(rid)
  send('pairFind',qr?{rid,qr}:{rid,code:digits})
  timer.current=window.setTimeout(()=>{if(rid===current.current){cancel();warn('Chưa kết nối được. Giữ mã mở trên điện thoại rồi thử lại.')}},18500)
 }
 const dismiss=()=>{cancel();send('permit',{value:false});close()}
 return <Sheet title="Ghép thiết bị" icon={<QrCode/>} close={dismiss}>
  <div className="invite-head"><span><Dot on={open}/><strong>{pc.name}</strong></span>{open?<ProgressLine until={pc.network.until}/>:<button className="text-link" onClick={()=>send('permit',{value:true})}>Mở lại</button>}</div>
  <p className="pair-how">Trên điện thoại, mở <b>Kết nối → Mã ghép và QR</b>.</p>
  <div className="segments pair-methods">
   <button type="button" aria-pressed={method==='digits'} onClick={()=>{cancel();warn('');select('digits')}}><KeyRound/>Nhập mã</button>
   <button type="button" aria-pressed={method==='qr'} onClick={()=>{cancel();warn('');select('qr')}}><QrCode/>Quét QR</button>
  </div>
  {!enabled?<div className="pair-turn-on"><Wifi/><span>{pc.lan?'Cần mạng Wi-Fi hoặc Ethernet.':'Bật Wi-Fi / LAN để ghép.'}</span>{!pc.lan&&<Button onClick={()=>send('setting',{key:'lan',value:true})}>Bật LAN</Button>}</div>:
   method==='digits'?<form className="pair-form" onSubmit={e=>{e.preventDefault();if(digits.length===6)find()}}>
    <input className="pair-input mono" aria-label="Mã ghép 6 số" inputMode="numeric" autoComplete="off" maxLength={12} autoFocus placeholder="000 000" value={digits.length>3?digits.slice(0,3)+' '+digits.slice(3):digits} onChange={e=>{warn('');change(e.target.value.replace(/\D/g,'').slice(0,6))}} disabled={!!busy}/>
    {!busy&&<Button type="submit" className="primary full" disabled={digits.length!==6}><ArrowRight/>Tìm điện thoại</Button>}
   </form>:<Scanner onCode={find} disabled={!!busy||!open}/>}
  {busy&&<div className="looking"><LoaderCircle className="spin"/><span>Đang tìm điện thoại…</span><Button className="thin" onClick={cancel}>Hủy</Button></div>}
  {error&&<ErrorBox text={error}/>}
  <div className="privacy-note"><ShieldCheck/>Chỉ ghép trong mạng nội bộ. Kiểm tra mã trên hai máy.</div>
  <div className="pair-links"><button type="button" onClick={()=>{cancel();ip()}}><Network/>Dùng IP<ChevronRight/></button>
   <button type="button" onClick={()=>{cancel();usb()}}><Usb/>Cáp USB<ChevronRight/></button></div>
 </Sheet>
}
