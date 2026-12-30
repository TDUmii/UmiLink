import {useEffect,useRef,useState,type PointerEvent} from 'react'
import {CircleAlert,Download,Film,Image as ImageIcon,LoaderCircle,Maximize,Minus,Play,Plus,RefreshCw,RotateCw,Settings2,Signal,ShieldCheck,Wifi} from 'lucide-react'
import {mobile,send,uid,usePackets,type MediaRef,type Part} from './link'
import {DataUsageSheet} from './DataUsage'
import {Button,GroupTitle,IconButton,Row,Sheet,Switch} from './Shared'

export type MediaSelection={entry:MediaRef;thread:string;project:string;item:string;cursor:string;index:number}
function size(bytes:number){
 if(!bytes)return ''
 const mb=bytes>=1_000_000,n=mb?Math.floor(bytes/10000)/100:Math.max(1,Math.ceil(bytes/1000))
 return n.toLocaleString('vi-VN',{maximumFractionDigits:2})+(mb?' MB':' KB')
}
function issue(m:MediaRef){
 if(m.issue==='large'||(m.kind==='video'?m.size>=200_000_000:m.size>50_000_000))return m.kind==='video'?'Chỉ xem video dưới 200 MB':'Ảnh vượt 50 MB'
 if(m.issue==='missing')return 'Không tìm thấy trên PC'
 return m.issue||!m.size?'Không có dữ liệu':''
}
export function MediaCards({row,open}:{row:Part;open?:(row:Part,index:number)=>void}){
 if(!row.media?.length&&!row.photos)return null
 const entries:MediaRef[]=row.media?.length?row.media:Array.from({length:row.photos!},(_,i)=>({
   key:'',name:row.photos===1?'Xem ảnh':'Ảnh '+(i+1),kind:'image',mime:'',size:0
 }))
 // Older hosts and cached rows may still describe a blocked path. Preserve
 // the original index for allowed items when opening a mixed row.
 if(entries.every(m=>m.issue==='scope'))return null
 return <div className="media-files">{entries.map((m,index)=>{
   if(m.issue==='scope')return null
   const video=m.kind==='video',problem=m.key?issue(m):''
   const title=video?'Xem video':'Xem ảnh'
   return <button type="button" key={m.key||index} className={'media-file'+(video?' movie':'')} disabled={!!problem}
     title={m.name} aria-label={[m.key?title:'',m.name,size(m.size),problem].filter(Boolean).join(' · ')} onClick={()=>open?.(row,index)}>
     <i>{video?<Film/>:<ImageIcon/>}</i>
     <span><strong>{m.name}</strong><small>{[problem||m.mime.split('/')[1]?.replace('quicktime','mov').toUpperCase()||'Ảnh',size(m.size)].filter(Boolean).join(' · ')}</small></span>
     {problem?<CircleAlert/>:video?<Play/>:<Download/>}
   </button>
 })}</div>
}

export function MediaSettings({close}:{close:()=>void}){
 const [policy,update]=useState<{images:boolean;videos:boolean}>()
 usePackets(p=>{if(p.kind==='mediaPolicy')update({images:p.images===true,videos:p.videos===true})})
 useEffect(()=>{send('mediaSettings')},[])
 return <Sheet title="Ảnh và video" icon={<ImageIcon/>} close={close}>
   <div className="media-options">
    <Row title="Chỉ tải khi bạn chạm" icon={<ShieldCheck/>} color="green" sub="Xóa bản xem tạm khi đóng hoặc rời ứng dụng."/>
    <GroupTitle>Dữ liệu di động</GroupTitle>
    <Row title="Ảnh" icon={<ImageIcon/>} color="violet" end={<Switch label="Ảnh qua dữ liệu di động" disabled={!policy} value={!!policy?.images} set={value=>send('mediaSetting',{target:'images',value})}/>}/>
    <Row title="Video dưới 200 MB" icon={<Film/>} color="blue" end={<Switch label="Video qua dữ liệu di động" disabled={!policy} value={!!policy?.videos} set={value=>send('mediaSetting',{target:'videos',value})}/>}/>
    <p className="media-advice"><Signal/><span>4G/5G, VPN và Wi-Fi tính phí có thể phát sinh cước. Khi được phép, ứng dụng vẫn hỏi trước mỗi lần tải video qua các mạng này.</span></p>
    <Button className="primary full" onClick={close}>Xong</Button>
   </div>
 </Sheet>
}

type Point={x:number;y:number}
type Zoom=Point&{scale:number}
const origin:Zoom={scale:1,x:0,y:0}
function Photo({url,name,failed}:{url:string;name:string;failed:()=>void}){
 const stage=useRef<HTMLDivElement>(null),image=useRef<HTMLImageElement>(null)
 const [zoom,set]=useState(origin),current=useRef(origin)
 const points=useRef(new Map<number,Point>()),lastTap=useRef(0),tap=useRef<Point|null>(null)
 const move=(scale:number,x:number,y:number)=>{
   const area=stage.current,pic=image.current
   if(!area||!pic?.naturalWidth)return
   const fit=Math.min(area.clientWidth/pic.naturalWidth,area.clientHeight/pic.naturalHeight)
   const dx=Math.max(0,(pic.naturalWidth*fit*scale-area.clientWidth)/2),dy=Math.max(0,(pic.naturalHeight*fit*scale-area.clientHeight)/2)
   const next={scale,x:Math.max(-dx,Math.min(dx,x)),y:Math.max(-dy,Math.min(dy,y))}
   current.current=next;set(next)
 }
 const magnify=(factor:number,anchor?:Point,pan:Point={x:0,y:0})=>{
   const z=current.current,scale=Math.min(6,Math.max(1,z.scale*factor)),ratio=scale/z.scale
   const rect=stage.current?.getBoundingClientRect()
   const x=anchor&&rect?anchor.x-rect.left-rect.width/2:0,y=anchor&&rect?anchor.y-rect.top-rect.height/2:0
   move(scale,x+(z.x-x)*ratio+pan.x,y+(z.y-y)*ratio+pan.y)
 }
 function down(e:PointerEvent<HTMLDivElement>){
   if(e.button!==0)return
   e.currentTarget.setPointerCapture(e.pointerId)
   const point={x:e.clientX,y:e.clientY}
   points.current.set(e.pointerId,point);tap.current=points.current.size===1?point:null
 }
 function drag(e:PointerEvent<HTMLDivElement>){
   const map=points.current,prev=map.get(e.pointerId)
   if(!prev)return
   const next={x:e.clientX,y:e.clientY},dx=next.x-prev.x,dy=next.y-prev.y
   if(tap.current&&Math.hypot(tap.current.x-next.x,tap.current.y-next.y)>7)tap.current=null
   map.set(e.pointerId,next)
   if(map.size===1){const z=current.current;move(z.scale,z.x+dx,z.y+dy);return}
   if(map.size!==2)return
   const other=[...map.entries()].find(([id])=>id!==e.pointerId)![1]
   const a=Math.hypot(other.x-prev.x,other.y-prev.y),b=Math.hypot(other.x-next.x,other.y-next.y)
   if(a>0&&b>0)magnify(b/a,{x:(prev.x+other.x)/2,y:(prev.y+other.y)/2},{x:dx/2,y:dy/2})
 }
 function up(e:PointerEvent<HTMLDivElement>){
   points.current.delete(e.pointerId)
   if(tap.current&&e.type==='pointerup'){
    const now=Date.now()
    if(now-lastTap.current<340){magnify(current.current.scale>1?.1:2.5,tap.current);lastTap.current=0}
    else lastTap.current=now
   }
   tap.current=null
 }
 return <>
  <div className="media-stage photo-stage" ref={stage} onPointerDown={down} onPointerMove={drag} onPointerUp={up} onPointerCancel={up}
    onWheel={e=>magnify(e.deltaY<0?1.2:1/1.2,{x:e.clientX,y:e.clientY})} onContextMenu={e=>e.preventDefault()}>
    <img ref={image} src={url} alt={name} draggable={false} onError={failed}
      style={{transform:'translate('+zoom.x+'px,'+zoom.y+'px) scale('+zoom.scale+')'}}/>
  </div>
  <div className="media-zoom">
   <IconButton label="Thu nhỏ ảnh" disabled={zoom.scale<=1} onClick={()=>magnify(1/1.5)}><Minus/></IconButton>
   <button type="button" className="media-fit" onClick={()=>move(1,0,0)} aria-label="Vừa khung"><Maximize/>{Math.round(100*zoom.scale)}%</button>
   <IconButton label="Phóng to ảnh" disabled={zoom.scale>=6} onClick={()=>magnify(1.5)}><Plus/></IconButton>
  </div>
 </>
}
function Movie({url,failed}:{url:string;failed:()=>void}){
 const [rotated,rotate]=useState(false)
 const ref=useRef<HTMLVideoElement>(null)
 useEffect(()=>{const el=ref.current;return()=>{if(el){el.pause();el.removeAttribute('src');el.load()}}},[])
 return <>
  <div className={'media-stage movie-stage'+(rotated?' sideways':'')} onContextMenu={e=>e.preventDefault()}>
    <video ref={ref} src={url} playsInline controls controlsList="nodownload noremoteplayback" disablePictureInPicture preload="metadata" onError={failed}/>
  </div>
  {mobile&&<div className="media-zoom"><button type="button" className="media-fit" onClick={()=>rotate(!rotated)}><RotateCw/>{rotated?'Xoay dọc':'Xoay ngang'}</button></div>}
 </>
}
export function MediaViewer({view,close}:{view:MediaSelection;close:()=>void}){
 const {entry:m}=view,video=m.kind==='video'
 const [options,settings]=useState(false),[url,show]=useState(''),[received,progress]=useState(0)
 const [problem,error]=useState<{message:string;code:string}>()
 const active=useRef(''),timer=useRef(0),closeRef=useRef(close);closeRef.current=close
 function stop(){
   clearTimeout(timer.current)
   if(active.current){send('mediaClose',{rid:active.current});active.current=''}
 }
 function fail(message:string,code='file'){stop();show('');error({message,code})}
 function touch(){clearTimeout(timer.current);timer.current=window.setTimeout(()=>fail('Chưa nhận được tệp. Kiểm tra kết nối với PC.','timeout'),40000)}
 function start(confirmed=false){
   if(document.visibilityState!=='visible')return
   stop();error(undefined);progress(0);show('')
   const rid=active.current=uid()
   const target={rid,project:view.project,thread:view.thread,item:view.item,cursor:view.cursor}
   touch()
   if(m.key)send('mediaOpen',{...target,key:m.key,mediaKind:m.kind,mime:m.mime,size:m.size,confirmed})
   else send('photo',{...target,index:view.index})
 }
 usePackets(p=>{
   if(p.kind==='mediaPolicy'&&options&&problem?.code==='blocked'&&(video?p.videos:p.images)===true){
     error({code:'allowed',message:video?'Kiểm tra dung lượng trước khi tải video.':'Bạn có thể tải ảnh trên mạng này.'})
   }
   if(p.kind==='mediaCleared'){stop();closeRef.current();return}
   if(!active.current||p.rid!==active.current)return
   if(p.kind==='mediaError'||p.kind==='error')fail(p.message||'Không tải được tệp.',p.code||'pc')
   else if(p.kind==='mediaProgress'&&p.size===m.size&&p.received>0&&p.received<=m.size){progress(p.received);touch()}
   else if(p.kind==='mediaReady'&&typeof p.url==='string'&&/^media\/(?:[0-9a-f]{24}|[0-9a-f-]{36})$/.test(p.url)){
      clearTimeout(timer.current);show(p.url)
   }else if(!m.key&&p.kind==='threadPhoto'&&/^data:image\/(?:jpeg|png|webp);base64,/.test(p.url)){
      clearTimeout(timer.current);show(p.url)
   }
 })
 useEffect(()=>{
   const hide=()=>{if(document.hidden){stop();closeRef.current()}}
   document.addEventListener('visibilitychange',hide)
   start()
   return()=>{document.removeEventListener('visibilitychange',hide);stop()}
 },[])
 const exit=()=>{stop();close()}
 const budget=problem?.code==='budget'
 const blocked=problem?.code==='blocked',confirm=problem?.code==='confirm',allowed=problem?.code==='allowed'
 const percent=m.size?Math.min(99,Math.floor(received*100/m.size)):0
 return <>
  <Sheet title={m.name} icon={video?<Film/>:<ImageIcon/>} close={exit} wide>
   <div className={'media-view'+(url?' displaying':'')}>
    {url?video?<Movie url={url} failed={()=>fail('Máy này không phát được video. Hãy thử bản MP4 có hình H.264 và tiếng AAC.')}/>:
      <Photo url={url} name={m.name} failed={()=>fail('Không đọc được ảnh. Hãy kiểm tra định dạng trên PC.')}/>:
     <div className="media-state" role="status">
      <div className={'media-symbol'+(problem?' problem':'')}>{allowed?<ShieldCheck/>:blocked?<Wifi/>:confirm?<Signal/>:problem?<CircleAlert/>:<LoaderCircle className="spin"/>}</div>
      <strong>{budget?'Vượt ngân sách dữ liệu':allowed?'Đã cho phép trong Cài đặt':blocked?'Đã chặn để tiết kiệm dữ liệu':confirm?'Tải video '+size(m.size)+'?':problem?'Chưa mở được tệp':received?'Đang tải · '+percent+'%':'Đang mở '+(video?'video':'ảnh')+'…'}</strong>
      {problem?<p>{problem.message}</p>:<>
       {m.size>0&&<span className="media-bytes">{received?size(received)+' / ':''}{size(m.size)}</span>}
       {received>0&&<progress max={m.size} value={received} aria-label="Đang nhận tệp"/>}
      </>}
      <div className="media-actions">
       {budget&&<Button className="primary" onClick={()=>settings(true)}><Signal/>Xem ngân sách</Button>}
       {blocked&&<Button className="primary" onClick={()=>settings(true)}><Settings2/>Mở cài đặt</Button>}
       {problem?<Button className={blocked||budget?'ghost':'primary'} onClick={()=>start(confirm)}>{confirm||allowed?<Download/>:<RefreshCw/>}{confirm?'Tải '+size(m.size):allowed?video?'Xem dung lượng':'Tải ảnh':'Thử lại'}</Button>:
        <Button className="ghost" onClick={exit}>Dừng tải</Button>}
       {confirm&&<Button className="ghost" onClick={exit}>Hủy</Button>}
      </div>
     </div>}
   </div>
  </Sheet>
  {options&&(budget?<DataUsageSheet close={()=>settings(false)}/>:<MediaSettings close={()=>settings(false)}/>)}
 </>
}
