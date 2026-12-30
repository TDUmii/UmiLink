import {useContext,useEffect,useRef,useState} from 'react'
import {ArrowLeft,ArrowUp,Check,ChevronRight,ChevronsUpDown,Eye,Hand,Keyboard,LockKeyhole,Monitor,MousePointer2,MousePointerClick,Move,RotateCw,Scan,ShieldCheck,Square,Usb,Wifi,X} from 'lucide-react'
import {Button,IconButton} from './Shared'
import {DataAllowance} from './DataUsage'
import {PhoneBattery} from './Monitor'
import {ScreenStage,type Frame,type Tool} from './ScreenStage'
import {ms,send,senderForPc,transport,uid,usePackets,type MonitorOptions,type Packet,type Phone} from './link'
import './screen.css'

type Props={phone:Phone;options?:MonitorOptions;access:()=>void;close:()=>void;modal:boolean}
type Lease={rid:string;control:boolean;index:number;lease:string;after:number;token:string;at:number;seq:number
 timer:number;timeout:number;pulling:boolean;decoding?:boolean;staticFrames:number;typing?:number}
type Battery={charging:boolean;level:number}
function ScreenArt(){
 return <svg className="screen-art" viewBox="0 0 304 158" aria-hidden="true">
  <defs>
   <linearGradient id="screenSky" x2=".84" y2="1"><stop stopColor="#3c357e"/><stop offset=".52" stopColor="#9086e8"/><stop offset="1" stopColor="#f8c39c"/></linearGradient>
   <linearGradient id="screenBase" x2=".7" y2="1"><stop stopColor="#a89af4"/><stop offset="1" stopColor="#585581"/></linearGradient>
   <clipPath id="screenGlass"><rect x="53" y="15" width="192" height="104" rx="7"/></clipPath>
  </defs>
  <ellipse cx="150" cy="143" rx="117" ry="5" fill="currentColor" opacity=".08"/>
  <path d="M134 123h30l5 16h14a3 3 0 0 1 3 3h-74a3 3 0 0 1 3-3h14Z" fill="url(#screenBase)"/>
  <rect x="46" y="8" width="206" height="119" rx="13" fill="#282741" stroke="#837fbc" strokeWidth="2"/>
  <g clipPath="url(#screenGlass)">
   <rect x="53" y="15" width="192" height="104" fill="url(#screenSky)"/>
   <circle cx="190" cy="55" r="17" fill="#ffdeb6"/>
   <path d="M47 91L93 45 125 77 149 62 187 88 231 51 260 78V125H47Z" fill="#585594"/>
   <path d="M46 81Q80 63 122 91T203 99L252 70V130H46Z" fill="#383969"/>
   <path d="M46 106Q98 87 163 110T265 81V130H46Z" fill="#252745"/>
   <path stroke="#e3d9fe" strokeWidth="3" strokeLinecap="round" d="M127 113h44" opacity=".65"/>
  </g>
  <circle cx="143" cy="64" r="21" stroke="#fcfaff" strokeWidth="1.5" fill="#ffffff20" strokeDasharray="4 5"/>
  <path d="M139 58l9 27 4-10 8 10 5-4-8-10 11-2Z" fill="white" stroke="#393554" strokeWidth="2" strokeLinejoin="round"/>
  <rect x="218" y="58" width="48" height="89" rx="10" fill="#24253c" stroke="#9692c7" strokeWidth="2"/>
  <rect x="222" y="63" width="40" height="79" rx="7" fill="#434171"/>
  <path d="M236 67h12M237 138h10" stroke="#b4b0da" strokeWidth="2" strokeLinecap="round"/>
  <rect x="224" y="87" width="36" height="26" rx="3" fill="url(#screenSky)"/>
  <path d="M224 107l10-11 8 9 9-6 9 8v6h-36Z" fill="#35355e"/>
  <circle cx="242" cy="123" r="4" fill="#6ae2c1"/>
  <path d="M35 39h-9m4.5-4.5v9m239-14h8m-4-4v8M17 96h9m-4.5-4.5v9" stroke="currentColor" strokeWidth="2" strokeLinecap="round" opacity=".65"/>
 </svg>
}
export function ScreenPage({phone,options,access,close,modal}:Props){
 const usage=useContext(DataAllowance),scope=options?.scope||'',sender=senderForPc(phone.selected)
 const local=!!options?.screenLocal&&(phone.via==='usb'||phone.via==='wifi')
 const paid=phone.via!=='usb'&&usage?.metered!==false
 const available=!!options?.screen&&!!scope&&local&&!paid
 const [control,choose]=useState(false),[active,show]=useState(false),[detail,quality]=useState(false)
 const [rotation,rotate]=useState('auto'),[tool,select]=useState<Tool>('touch')
 const [keyboard,write]=useState(false),[text,edit]=useState(''),[sending,block]=useState(false)
 const [frame,update]=useState<Frame>(),[notice,warn]=useState(''),[problem,error]=useState('')
 const [battery,charge]=useState<Battery>(),[display,pick]=useState({count:1,index:0})
 const canvas=useRef<HTMLCanvasElement>(null),session=useRef<Lease|undefined>(undefined)
 const visible=useRef(true),sharp=useRef(false),messageTimer=useRef(0)
 const name=phone.alias||phone.host
 const report=(message:string)=>{
   window.clearTimeout(messageTimer.current);warn(message)
   messageTimer.current=window.setTimeout(()=>warn(''),3300)
 }
 function retire(){
   const s=session.current
   session.current=undefined
   window.clearTimeout(messageTimer.current)
   if(s){
     window.clearTimeout(s.timer);window.clearTimeout(s.timeout)
     sender('screenStop',{scope,rid:s.rid,lease:s.lease})
   }
   if(canvas.current)canvas.current.width=0
 }
 function stop(message=''){
   retire();show(false);update(undefined);edit('');write(false);block(false);charge(undefined);warn('');error(message)
   rotate('auto');pick({count:1,index:0});choose(false)
 }
 useEffect(()=>{
   const hide=()=>{if(document.hidden&&session.current)stop('Đã dừng khi ứng dụng vào nền.')}
   document.addEventListener('visibilitychange',hide)
   return()=>{document.removeEventListener('visibilitychange',hide);retire()}
 },[])
 useEffect(()=>{
   if(!available&&session.current)stop('Quyền hoặc kết nối đã thay đổi.')
 },[available])
 useEffect(()=>{
   if(active)sender('monitorDisplay',{scope,screen:true,full:true,rotation})
 },[active,rotation,scope])
 useEffect(()=>{if(active)return()=>send('monitorDisplay',{full:false})},[active])
 function deadline(s:Lease){
   clearTimeout(s.timeout)
   s.timeout=window.setTimeout(()=>{if(session.current===s)stop('PC chưa phản hồi. Hãy kiểm tra kết nối rồi thử lại.')},6000)
 }
 function begin(want:boolean,index=0){
   if(!available||!visible.current||document.hidden||modal)return
   retire();warn('');error('');update(undefined);edit('');write(false);block(false);select('touch')
   const s:Lease={rid:uid(),control:want,index,lease:'',after:0,token:'',at:0,seq:0,timer:0,timeout:0,pulling:false,staticFrames:0}
   session.current=s;choose(want);show(true);deadline(s)
   sender('screenStart',{rid:s.rid,scope,control:want,index})
 }
 function pull(s:Lease,delay:number){
   clearTimeout(s.timer)
   if(s.pulling||!s.lease)return
   s.timer=window.setTimeout(()=>{
     if(session.current!==s||!visible.current||document.hidden||s.pulling)return
     s.pulling=true;deadline(s)
     sender('screenPull',{scope,rid:s.rid,lease:s.lease,after:s.after,detail:sharp.current})
   },delay)
 }
 async function draw(s:Lease,p:Packet){
   if(!s.pulling||s.decoding||p.number!==s.after+1||!p.token)return
   s.decoding=true
   const w=p.width,h=p.height
   if(!Number.isInteger(w)||!Number.isInteger(h)||w<=0||h<=0||w>1440||h>1440){stop('Kích thước hình không hợp lệ.');return}
   try{
     if(p.same!==true){
       if(typeof p.jpeg!=='string'||p.jpeg.length>327680)throw Error()
       const image=new Image()
       image.src='data:image/jpeg;base64,'+p.jpeg
       await image.decode()
       if(session.current!==s||document.hidden||!visible.current)return
       const c=canvas.current
       if(!c||image.naturalWidth!==w||image.naturalHeight!==h)throw Error()
       if(c.width!==w||c.height!==h){c.width=w;c.height=h}
       c.getContext('2d',{alpha:false})!.drawImage(image,0,0)
       s.staticFrames=0
     }else if(!s.after||canvas.current?.width!==w||canvas.current?.height!==h)throw Error()
     else s.staticFrames++
     clearTimeout(s.timeout)
     s.pulling=false;s.decoding=false;s.token=p.token;s.at=performance.now();s.after=p.number
     update({width:w,height:h,x:p.x,y:p.y})
     pull(s,s.staticFrames>=3?900:sharp.current?430:265)
   }catch{if(session.current===s)stop('Không đọc được khung hình từ PC. Hãy mở lại.')}
 }
 function input(data:Record<string,unknown>){
   const s=session.current
   if(!s?.control||!available||!visible.current||document.hidden||modal||!s.token||document.querySelector('.scrim'))return
   if(performance.now()-s.at>2100){report('Đang chờ ảnh mới. Chưa gửi thao tác.');pull(s,0);return}
   if(data.action==='text'){if(s.typing||!text.length)return;s.typing=s.seq+1;block(true)}
   sender('screenInput',{...data,scope,rid:s.rid,lease:s.lease,token:s.token,seq:++s.seq})
   s.staticFrames=0;pull(s,70)
 }
 usePackets(p=>{
   const s=session.current
   if(p.kind==='back'&&!modal&&!document.querySelector('.scrim')){
     if(keyboard)write(false)
     else if(s)stop()
     else close()
     return
   }
   if(p.kind==='monitorVisibility'){
     visible.current=!!p.visible
     if(!visible.current&&s)stop('Đã dừng khi ứng dụng vào nền.')
     return
   }
   if(p.kind==='phoneBattery'&&s&&!p.host&&p.scope===scope){
     charge(Number.isInteger(p.level)&&p.level>=0&&p.level<=100?{level:p.level,charging:!!p.charging}:undefined);return
   }
   if(!s||p.host!==phone.selected||p.scope!==scope||p.rid!==s.rid||document.hidden||!visible.current)return
   if(p.kind==='screenEnded'){stop(p.message||'PC đã dừng chia sẻ.');return}
   if(p.kind==='screenReady'&&!s.lease&&p.lease&&p.control===s.control&&p.index===s.index){
     s.lease=p.lease;pick({count:p.count,index:p.index});pull(s,0);return
   }
   if(!s.lease||p.lease!==s.lease)return
   if(p.kind==='screenFrame')void draw(s,p)
   if(p.kind==='screenAck'){
     if(p.seq===s.typing){block(false);s.typing=undefined;if(!p.message)edit('')}
     if(p.message)report(p.message)
   }
 })
 function flipQuality(){
   sharp.current=!detail;quality(!detail)
   const s=session.current
   if(s){s.staticFrames=0;pull(s,0)}
 }
 if(!active)return <main className="screen-start scroll" aria-label="Màn hình PC">
   <div className="screen-intro">
    <header><IconButton label="Quay lại" onClick={close}><ArrowLeft/></IconButton><h1>Màn hình PC</h1>
     <span className={local?'online':''}>{phone.via==='usb'?<Usb/>:<Wifi/>}{transport(phone.via)}</span></header>
    <div className="screen-welcome"><ScreenArt/><h2>{name}</h2>
     <p>{!local?'Kết nối điện thoại và PC vào cùng mạng Wi-Fi hoặc dùng cáp USB. Chế độ này tắt khi đi qua Internet.':
      paid?'Hãy dùng Wi-Fi không tính phí hoặc kết nối USB để xem màn hình.':
      !options?.screen?'Bật quyền Màn hình PC cho điện thoại này trong mục Thiết bị trên Windows. Bạn cũng có thể gửi yêu cầu từ đây.':
      'Xem màn hình qua kết nối nội bộ. Chạm để thao tác khi bạn cần điều khiển.'}</p>
    </div>
    {problem&&<div role="status" className="screen-ended">{problem}</div>}
    {available?<><div className="screen-choices" role="group" aria-label="Cách dùng màn hình">
     {([['Chỉ xem','Phóng to và di chuyển ảnh',Eye],['Điều khiển','Chạm, cuộn, kéo thả và nhập chữ',MousePointerClick]] as const).map(([label,hint,Icon],i)=>
      <button type="button" key={label} aria-pressed={control===!!i} onClick={()=>choose(!!i)}><i><Icon/></i><span><strong>{label}</strong><small>{hint}</small></span><b>{control===!!i&&<Check/>}</b></button>)}
    </div>
    <Button className="primary full screen-go" onClick={()=>begin(control)}>{control?'Bắt đầu điều khiển':'Bắt đầu xem'}<ChevronRight/></Button></>:
     local&&!paid?<Button className="primary full screen-go" onClick={access}><LockKeyhole/>Quản lý quyền trên PC</Button>:
     <Button className="full screen-go" onClick={close}><ArrowLeft/>Quay lại</Button>}
    <div className="screen-privacy"><ShieldCheck/><span>PC hiện nút Dừng trong suốt phiên. Hình ảnh không lưu thành tệp. Phiên tự dừng sau 15 phút hoặc khi bạn rời ứng dụng.</span></div>
   </div>
 </main>
 const hint=!control?'Chỉ xem · Chụm hai ngón để thu phóng':tool==='pan'?'Kéo ảnh để xem vùng khác':tool==='drag'?'Kéo từ điểm đầu rồi thả tại đích':'Chạm để nhấp · Giữ để nhấp phải · Vuốt để cuộn'
 const toolButton=(mode:Tool,label:string,icon:React.ReactNode)=><button type="button" aria-pressed={tool===mode&&!keyboard} onClick={()=>{write(false);select(mode)}}>{icon}<span>{label}</span></button>
 return <main className="screen-live" aria-label="Phiên màn hình PC">
   <header>
    <div className="screen-ident"><strong><i/>{name}</strong><small>{transport(phone.via)}{phone.stats?.rtt!=null?' · '+ms(phone.stats.rtt)+' ms':''}{frame?' · '+frame.width+' × '+frame.height:''}</small></div>
    <PhoneBattery value={battery}/>
    <IconButton label="Xoay màn hình" onClick={()=>rotate(innerWidth>innerHeight?'portrait':'landscape')}><RotateCw/></IconButton>
    <button type="button" className="screen-stop" onClick={()=>stop()}><Square/>Dừng</button>
   </header>
   <ScreenStage key={session.current?.rid} frame={frame} control={control} input={input} canvas={canvas} tool={tool} waiting={!frame}/>
   {notice&&<div className="screen-note" role="status">{notice}</div>}
   {keyboard&&control?<div className="screen-typing">
    <div className="screen-keys">{[['Escape','Esc'],['Tab','Tab'],['ArrowLeft','←'],['ArrowUp','↑'],['ArrowDown','↓'],['ArrowRight','→'],['Backspace','⌫'],['Enter','Enter']].map(([key,label])=>
      <button type="button" key={key} aria-label={key} onPointerDown={e=>e.preventDefault()} onClick={()=>input({action:'key',key})}>{label}</button>)}</div>
    <form onSubmit={e=>{e.preventDefault();input({action:'text',text})}}>
     <IconButton label="Đóng bàn phím" onClick={()=>write(false)}><X/></IconButton>
     <input autoFocus autoComplete="off" autoCorrect="off" spellCheck={false} aria-label="Nhập chữ vào PC" placeholder="Gõ vào ô đang chọn trên PC" maxLength={160} value={text} readOnly={sending} onChange={e=>edit(e.target.value)}/>
     <button type="submit" className="screen-send" aria-label="Gõ vào PC" disabled={sending||!text.length}><ArrowUp/></button>
    </form>
   </div>:<>
    <div className="screen-hint">{hint}</div>
    <div className="screen-tools">
     <button type="button" className="screen-mode" aria-pressed={control} aria-label={control?'Chuyển sang chỉ xem':'Bật điều khiển'} onClick={()=>begin(!control,display.index)}>{control?<MousePointer2/>:<Eye/>}<span>{control?'Điều khiển':'Chỉ xem'}</span></button>
     {control&&toolButton('touch','Chạm',<Hand/>)}
     {control&&toolButton('drag','Kéo thả',<Move/>)}
     {control&&toolButton('pan','Dời ảnh',<Scan/>)}
     {control&&<button type="button" onClick={()=>write(true)}><Keyboard/><span>Bàn phím</span></button>}
     {display.count>1&&<button type="button" aria-label="Đổi màn hình PC" onClick={()=>begin(control,(display.index+1)%display.count)}><Monitor/><span>{display.index+1}/{display.count}</span></button>}
     <button type="button" aria-label={detail?'Dùng chế độ nhẹ':'Tăng độ nét'} onClick={flipQuality}><ChevronsUpDown/><span>{detail?'Nét':'Nhẹ'}</span></button>
    </div>
   </>}
 </main>
}
