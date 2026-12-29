import {useEffect,useRef,useState} from 'react'
import {Check,ChevronLeft,Hand,Home,Layers,LoaderCircle,Maximize,Minimize,Monitor,MonitorSmartphone,RefreshCw,Square,SquareArrowOutUpRight} from 'lucide-react'
import {send,transport,type PC,type Phone,usePackets} from './link'
import {Button,IconButton,Row,Sheet,Switch,Dot} from './Shared'

type Invite={session:string;host:string;control:boolean;quality:string;touchReady:boolean}
export function CastConsent({phone}:{phone:Phone}){
 const [invite,set]=useState<Invite>(),[active,on]=useState(false),[input,allow]=useState(false),[busy,wait]=useState(false)
 const [choice,touch]=useState(false)
 usePackets(p=>{
   if(p.kind==='castRequest'){set(p as unknown as Invite);touch(false);wait(false)}
   if(p.kind==='casting'){on(p.active);allow(!!p.control);set(undefined);wait(false)}
   if(p.kind==='mobile'&&p.status!=='online'){set(undefined);on(false);wait(false)}
 })
 const decline=()=>{if(invite)send('castDecline',{session:invite.session});set(undefined);wait(false)}
 if(active)return <div className="cast-alert"><Dot pulse/><span>{input?'PC đang điều khiển':'Đang chiếu lên'} · {phone.host}</span><button onClick={()=>send('castStop')}><Square/>Dừng</button></div>
 if(!invite)return null
 const enabled=phone.touchReady||invite.touchReady
 return <Sheet title="Chia sẻ màn hình?" close={decline} icon={<MonitorSmartphone/>}>
   <Row title={invite.host} icon={<Monitor/>} color="violet" sub={'PC đã ghép · '+transport(phone.via)}/>
   <p>PC này sẽ thấy nội dung bạn chọn chia sẻ, có thể gồm tin nhắn và thông báo. Tránh mở thông tin riêng tư khi đang chiếu.</p>
   {invite.control&&<><Row icon={<Hand/>} title="Cho phép chạm và vuốt" sub={enabled?'Chỉ trong phiên này. Không thể thao tác khi khóa máy.':'Cần bật dịch vụ Umi Link trong Trợ năng trên Android.'} end={<Switch label="Cho phép chạm và vuốt" value={enabled&&choice} set={touch} disabled={!enabled||busy}/>}/>
    {!enabled&&<Button className="full" onClick={()=>send('touchSettings')}>Mở cài đặt Trợ năng<SquareArrowOutUpRight/></Button>}</>}
   <p className="fine">Dừng bằng nút Dừng trong Umi Link hoặc thông báo Android. Khóa màn hình cũng sẽ dừng chiếu.</p>
   <div className="sheet-buttons"><Button onClick={decline}>Từ chối</Button><Button className="primary" disabled={busy} onClick={()=>{
    wait(true);send('castAccept',{session:invite.session,control:invite.control&&enabled&&choice,quality:invite.quality})
   }}>{busy?<LoaderCircle className="spin"/>:<Check/>}{choice?'Cho phép':'Chỉ chia sẻ'}</Button></div>
 </Sheet>
}

const act=(action:string,params:Record<string,unknown>={})=>send('castCommand',{action,...params})
function codecId(bytes:Uint8Array){
 for(let i=0;i<Math.min(bytes.length-8,250);i++){
  if(bytes[i]===0&&bytes[i+1]===0&&bytes[i+2]===1&&(bytes[i+3]&31)===7){
    return 'avc1.'+[bytes[i+4],bytes[i+5],bytes[i+6]].map(x=>x.toString(16).padStart(2,'0')).join('')
  }
 }
 return 'avc1.42e028'
}
type VideoEvent=Event&{getBuffer:()=>ArrayBuffer;additionalData:{type:string}}
// WebView2 transfers ownership of every shared buffer to the page. Release it
// even if the final frame arrives while switching away from the viewer.
let videoSink:((e:Event)=>void)|undefined
const videoWeb=window.chrome?.webview as unknown as (EventTarget&{releaseBuffer:(b:ArrayBuffer)=>void})|undefined
videoWeb?.addEventListener('sharedbufferreceived',(event:Event)=>{
 const e=event as VideoEvent
 if(e.additionalData?.type!=='android')return
 if(videoSink)videoSink(event)
 else videoWeb.releaseBuffer(e.getBuffer())
})
export function CastViewer({pc}:{pc:PC}){
 const c=pc.cast
 const [big,full]=useState(false),[frames,setFrames]=useState(0),[error,issue]=useState('')
 const surface=useRef<HTMLCanvasElement>(null)
 const start=useRef({x:0,y:0,time:0})
 const [signal,received]=useState(false)
 useEffect(()=>{
  if(c.state!=='running')return
  const web=window.chrome?.webview as unknown as EventTarget&{releaseBuffer:(b:ArrayBuffer)=>void}
  let decoder:VideoDecoder|undefined,seenKey=false,expected=0,rendered=0,last=performance.now(),keyTime=0,clean=false
  const cv=surface.current!
  const ctx=cv.getContext('2d',{alpha:false,desynchronized:true})!
  const key=()=>{if(performance.now()-keyTime>650){keyTime=performance.now();act('refresh')}}
  const reset=()=>{if(decoder?.state!=='closed')decoder?.close();decoder=undefined;seenKey=false;key()}
  let codec=''
  const handle=(event:Event)=>{
   const e=event as VideoEvent
   if(e.additionalData?.type!=='android')return
   const buf=e.getBuffer()
   try{
    if(!('VideoDecoder'in window)){issue('WebView2 chưa hỗ trợ giải mã H.264. Dùng chế độ USB hoặc cập nhật WebView2.');return}
    const head=new DataView(buf),bytes=new Uint8Array(buf,20)
    if(head.getUint16(0)!==0x5541||head.getUint8(2)!==1||bytes.length<4)return
    const seq=head.getUint32(4),sync=head.getUint8(3)===1,pts=Number(head.getBigInt64(12))
    if(expected&&seq!==expected)seenKey=false
    expected=seq+1
    if(!sync&&!seenKey){key();return}
    if(decoder&&decoder.decodeQueueSize>6){reset();return}
    if(sync){
      const next=codecId(bytes)
      if(!decoder||decoder.state==='closed'||codec!==next){
       if(decoder&&decoder.state!=='closed')decoder.close()
       codec=next
       decoder=new VideoDecoder({output:frame=>{
        try{
         if(clean)return
         if(cv.width!==frame.displayWidth||cv.height!==frame.displayHeight){cv.width=frame.displayWidth;cv.height=frame.displayHeight}
         ctx.drawImage(frame,0,0,cv.width,cv.height);rendered++;received(true);issue('')
        } finally{frame.close()}
       },error:()=>{if(!clean){issue('Đang khôi phục luồng hình…');reset()}}})
       decoder.configure({codec,optimizeForLatency:true,hardwareAcceleration:'no-preference'})
      }
      seenKey=true
    }
    decoder?.decode(new EncodedVideoChunk({type:sync?'key':'delta',timestamp:pts,data:bytes}))
   }catch{issue('Chưa giải mã được hình. Hãy làm mới hoặc chuyển sang USB.');reset()}
   finally{web.releaseBuffer(buf)}
  }
  videoSink=handle
  const tick=window.setInterval(()=>{const t=performance.now();setFrames(Math.round(rendered*1000/(t-last)));last=t;rendered=0;if(!seenKey)key()},1200)
  act('refresh')
  return()=>{clean=true;clearInterval(tick);if(videoSink===handle)videoSink=undefined;if(decoder&&decoder.state!=='closed')decoder.close()}
 },[c.state,c.width,c.height])
 function stop(){send('castStop')}
 function pos(e:React.MouseEvent<HTMLCanvasElement>){
   const r=e.currentTarget.getBoundingClientRect()
   return {x:Math.min(1,Math.max(0,(e.clientX-r.left)/r.width)),y:Math.min(1,Math.max(0,(e.clientY-r.top)/r.height))}
 }
 if(c.state==='waiting')return <div className="cast-wait"><LoaderCircle className="spin"/><div className="grow"><strong>Chờ {c.name} xác nhận</strong><p>Trên điện thoại, chọn quyền chia sẻ rồi xác nhận trong hộp thoại Android.</p></div><Button onClick={stop}>Hủy</Button></div>
 if(c.state!=='running')return null
 return <div className={'cast-viewer '+(big?'fullsize':'')}>
  <div className="cast-canvas">
    <canvas ref={surface} aria-label="Màn hình điện thoại" className={c.control?'controllable':''} width={c.width} height={c.height}
     style={{aspectRatio:c.width+'/'+c.height}}
     onPointerDown={e=>{if(!c.control||!signal||e.button!==0)return;e.currentTarget.setPointerCapture(e.pointerId);start.current={...pos(e),time:performance.now()}}}
     onPointerUp={e=>{
      if(!c.control||!start.current.time||e.button!==0)return
      const a=start.current,b=pos(e),duration=Math.round(performance.now()-a.time)
      const drag=Math.hypot((a.x-b.x)*c.width,(a.y-b.y)*c.height)>12
      act(drag?'swipe':duration>520?'hold':'tap',{x:a.x,y:a.y,endX:b.x,endY:b.y,duration})
      start.current.time=0
     }}
     onPointerCancel={()=>{start.current.time=0}}
     onContextMenu={e=>{e.preventDefault();if(c.control)act('back')}}
     onWheel={e=>{if(c.control){const a=pos(e);act('swipe',{x:a.x,y:.54,endX:a.x,endY:e.deltaY>0?.28:.8,duration:190})}}}/>
    {!signal&&<div className="cast-loading"><LoaderCircle className="spin"/>Đang nhận hình…</div>}
  </div>
  <aside>
    <div className="flex gap"><Dot pulse/><strong>{c.name}</strong></div><p>{transport(c.via||'usb')} · H.264</p><p>{c.width} × {c.height} · {frames} FPS</p>
    {error&&<p className="red">{error}</p>}
    <div className="cast-way">{c.control?'Có thể chạm và vuốt':'Đang chỉ xem'}</div>
    {c.control?<><div className="cast-buttons"><IconButton label="Quay lại" onClick={()=>act('back')}><ChevronLeft/></IconButton><IconButton label="Trang chủ" onClick={()=>act('home')}><Home/></IconButton><IconButton label="Đa nhiệm" onClick={()=>act('recent')}><Layers/></IconButton></div><p className="fine">Bấm để chạm, giữ và kéo để vuốt. Chuột phải để quay lại.</p></>:<p className="fine">Để điều khiển, bật dịch vụ Umi Link trong Trợ năng và cho phép chạm khi bắt đầu phiên mới.</p>}
    <Button onClick={()=>full(!big)}>{big?<Minimize/>:<Maximize/>}{big?'Thu gọn':'Phóng to'}</Button>
    <Button onClick={()=>act('refresh')}><RefreshCw/>Làm mới hình</Button>
    <Button className="danger" onClick={stop}><Square/>Dừng chiếu</Button>
  </aside>
 </div>
}
