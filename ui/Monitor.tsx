import {createContext,memo,useMemo,useContext,useEffect,useRef,useState,useSyncExternalStore,type ReactNode} from 'react'
import {ArrowDown,ArrowUp,BatteryCharging,BatteryMedium,Camera,Check,ChevronRight,HardDrive,LoaderCircle,LockKeyhole,Maximize,MessageCircleQuestion,Mic,MicOff,Minimize,MonitorDot,RefreshCw,RotateCw,ShieldCheck,Signal,Volume2,VolumeX,Zap} from 'lucide-react'
import {Button,IconButton} from './Shared'
import {Clock3,LayoutGrid,Leaf,MonitorPlay} from 'lucide-react'
import {cleanTrack,MusicCard,type Track} from './MusicCard'
import {GridEditor,MonitorGrid} from './MonitorGrid'
import {defaultTiles,type Orientation,type Board,type Widget} from './deskGrid'
import {DataAllowance} from './DataUsage'
import {QuotaBar} from './Quota'
import {deskColors,safeDesign} from './deskTheme'
import {ms,send,senderForPc,transport,uid,usePackets,type DeskDesign,type DeskLayout,type MonitorOptions,type Phone,type Quota} from './link'
import './monitor.css'

export const MonitorMenu=createContext<(()=>void)|undefined>(undefined)
type Maybe=number|null
type Vitals={cpu:Maybe;memory:Maybe;available:Maybe;drive:Maybe;free:Maybe;down:Maybe;up:Maybe;battery:Maybe;mains:boolean|null;uptime:number}
type Audio={volume:Maybe;speaker:boolean|null;mic:boolean|null;ticket:string}
type Sample={vitals?:Vitals;audio?:Audio;shotTicket?:string}
type BatteryState={level:number;charging:boolean}
type Point={time:number;cpu:Maybe;ram:Maybe}
type Command={target:'speaker'|'mic';value:boolean;ticket:string}
type Props={phone:Phone;quota?:Quota;shareQuota:boolean;options?:MonitorOptions;full:boolean;expand:(v:boolean)=>void;access:()=>void;pending:number;chats:()=>void;screen?:()=>void;board:Board;save:(b:Board)=>boolean;editing:boolean;cancel:()=>void;settings:()=>void}
const pct=(n?:Maybe)=>n==null?'—':Math.max(0,Math.round(n))
const decimal=(n:number)=>n.toLocaleString('vi-VN',{maximumFractionDigits:n<10?1:0})
const ram=(v?:Vitals)=>v?.memory&&v.available!=null?Math.round(100*(1-v.available/v.memory)):null
const size=(v?:Maybe)=>v==null?'—':v<1024?decimal(v)+' MiB':decimal(v/1024)+' GiB'
const rate=(v?:Maybe)=>v==null?'—':v<1000?Math.round(v)+' B/s':v<1e6?decimal(v/1000)+' kB/s':decimal(v/1e6)+' MB/s'
const uptime=(t?:number)=>t==null?'—':(t>=86400?Math.floor(t/86400)+'n ':'')+Math.floor(t%86400/3600)+'g '+Math.floor(t%3600/60)+'p'
const clockFormat=new Intl.DateTimeFormat('vi-VN',{hour12:false,hour:'2-digit',minute:'2-digit',second:'2-digit'})
const time=(t:number)=>clockFormat.format(t)
const point=(r:number,a:number)=>[80+r*Math.cos(a*Math.PI/180),76+r*Math.sin(a*Math.PI/180)].map(n=>n.toFixed(2)).join(' ')
const dialPath='M'+point(62,142)+' A62 62 0 1 1 '+point(62,398)
const ticks=Array.from({length:51},(_,i)=>'M'+point(i%5===0?68:70,142+5.12*i)+' L'+point(73,142+5.12*i)).join(' ')
const Gauge=memo(function Gauge({name,value,detail}:{name:'CPU'|'RAM';value:Maybe;detail:string}){
 const filled=value==null?0:Math.min(100,Math.max(0,value))
 const [x,y]=point(62,142+filled*2.56).split(' ')
 return <div className={'desk-gauge '+name.toLowerCase()} role="img" aria-label={name+' '+(value==null?'chờ số liệu':pct(value)+'%')+' · '+detail}>
   <svg viewBox="0 0 160 125" aria-hidden="true" focusable="false">
    <path className="dial-ticks" d={ticks}/>
    <path className="dial-track" pathLength="100" d={dialPath}/>
    {filled>0&&<path className="dial-value" pathLength="100" strokeDasharray={filled+' 100'} d={dialPath}/>}
    {value!=null&&<circle className="dial-cap" cx={x} cy={y} r="3.3"/>}
    <text x="80" y="50" className="dial-label">{name}</text>
    <text x="80" y="86" className="dial-number">{pct(value)}{value!=null&&<tspan className="dial-unit">%</tspan>}</text>
    <text x="80" y="105" className="dial-detail">{detail}</text>
   </svg>
   <span className="dial-compact" aria-hidden><b>{name}</b><span>{pct(value)}{value!=null?'%':''}</span><i><i style={{width:filled+'%'}}/></i></span>
 </div>
})
// Plot only measurements received during the last minute. A stalled link or a
// reconnect makes a gap. There is deliberately no invented initial waveform.
const Trace=memo(function Trace({points}:{points:Point[]}){
 const {path,seconds}=traceScale(points)
 return <div className="desk-trace" aria-label="CPU và RAM trong 60 giây gần nhất" role="img">
  <svg viewBox="0 0 300 42" preserveAspectRatio="none" aria-hidden>
    <path className="trace-grid" d="M0 2H300 M0 21H300 M0 40H300 M50 1V41 M100 1V41 M150 1V41 M200 1V41 M250 1V41"/>
    <path className="trace-memory" d={path('ram')}/><path className="trace-cpu" d={path('cpu')}/>
  </svg>
  <span>{seconds} s</span>
 </div>
})
function traceScale(points:Point[]){
 const end=points.at(-1)?.time||0,duration=end-(points[0]?.time||end)
 const seconds=duration<=10000?10:duration<=30000?30:60
 function path(key:'cpu'|'ram'){
   let d='',last:number|undefined
   for(const p of points){
     const value=p[key]
     if(value==null){last=undefined;continue}
     const x=300-300*(end-p.time)/(seconds*1000),y=39-36*value/100
     d+=(last!==undefined&&p.time-last<=7500?'L':'M')+x.toFixed(1)+' '+y.toFixed(1)+' '
     last=p.time
   }
   return d
 }
 return {path,seconds}
}
function SignalMeter({layout,id,value,detail,points}:{layout:DeskLayout;id:'cpu'|'ram';value:Maybe;detail:string;points:Point[]}){
 const filled=value==null?0:Math.max(0,Math.min(value,100))
 const plot=layout==='wave'?traceScale(points):undefined
 return <div className={'desk-reading '+id}>
   <div className="reading-text"><span>{id.toUpperCase()}</span><b>{pct(value)}{value!=null&&<small>%</small>}</b><span>{detail}</span></div>
   {plot?<div className="desk-wave">
      <svg viewBox="0 0 300 42" preserveAspectRatio="none" role="img" aria-label={id.toUpperCase()+' · '+plot.seconds+' giây'}>
        <path className="trace-axis" d="M0 2H300 M0 21H300 M0 40H300 M75 0V42 M150 0V42 M225 0V42"/>
        <path d={plot.path(id)}/>
      </svg>
    </div>:layout==='led'?<div className="desk-led" aria-hidden>
      {Array.from({length:30},(_,i)=><i key={i} className={i<Math.round(filled*.3)?'lit':''}/>)}
    </div>:<div className="reading-line"><i style={{transform:'scaleX('+filled/100+')'}}/></div>}
 </div>
}
function metricWidgets(v:Vitals|undefined,points:Point[],off:boolean,layout:DeskLayout,now:number,saving:boolean){
 const used=v?.memory&&v.available!=null?v.memory-v.available:null
 const Battery=v?.mains?BatteryCharging:BatteryMedium
 const history=points.flatMap(p=>p.cpu==null?[]:[p.cpu])
 const cpuNote=v?.cpu==null?'Đang lấy mẫu':v.battery!=null?uptime(v.uptime):
   history.length<2?'Hiện tại':'Trung bình '+pct(history.reduce((sum,n)=>sum+n,0)/history.length)+'%'
 const ramNote=used==null||!v?.memory?'Đang lấy mẫu':decimal(used/1024)+' / '+decimal(v.memory/1024)+' GiB'
 function meter(id:'cpu'|'ram',value:Maybe,detail:string){
  if(off)return <div className="metric-off"><MonitorDot/><strong>{id.toUpperCase()}</strong><span>PC đã ẩn thông số</span></div>
  return layout==='orbit'?<Gauge name={id==='cpu'?'CPU':'RAM'} value={value} detail={detail}/>:
   <SignalMeter id={id} value={value} layout={layout} points={points} detail={detail}/>
 }
 return {
  cpu:meter('cpu',v?.cpu??null,cpuNote),ram:meter('ram',ram(v),ramNote),
  history:<Trace points={points}/>,
  network:<div className="desk-facts">
    <div><span><ArrowDown/>Tải xuống</span><b>{rate(v?.down)}</b></div>
    <div><span><ArrowUp/>Tải lên</span><b>{rate(v?.up)}</b></div>
  </div>,
  storage:<div className="desk-facts">
    <div title={'Ổ hệ thống · '+size(v?.drive)}><span><HardDrive/>Còn trống</span><b>{size(v?.free)}</b></div>
    {v?.battery!=null?<div><span><Battery/>Pin PC</span><b>{v.battery}%</b></div>:
     <div><span><Clock3/>Đã chạy</span><b>{uptime(v?.uptime)}</b></div>}
  </div>,
  clock:<div className="desk-clock"><time>{time(now).slice(0,5)}{!saving&&<i>{time(now).slice(-2)}</i>}</time>
   <span>{new Date(now).toLocaleDateString('vi-VN',{weekday:'long',day:'numeric',month:'long'})}</span></div>
 }
}
function Limits({quota:q,enabled}:{quota?:Quota;enabled:boolean}){
 if(!enabled||!q?.available)return <section className="desk-limits muted-limit"><strong>Hạn mức Codex</strong><p>{!enabled?'PC đang tắt chia sẻ hạn mức.':q?.message||'Chưa có số liệu từ Codex.'}</p></section>
 const cap=Math.max(100,(q.source==='personal'?1:q.loaded||q.members)*100)
 const label=q.source==='personal'?'Cá nhân':q.loaded+' tài khoản'
 return <QuotaBar q={q} trigger={open=>
  <button type="button" className="desk-limits" aria-label="Xem hạn mức và giờ hồi Codex" onClick={open}>
   <span className="desk-limit-title"><strong>Codex</strong><span>{label}</span>
    {q.speed!=null&&<span className="desk-rate"><Zap/>{q.speed.toLocaleString('vi-VN',{maximumFractionDigits:1,minimumFractionDigits:1})} tok/s</span>}<ChevronRight/></span>
   {([['5 giờ',q.five],['Tuần',q.week]] as const).map(([label,n])=>
    <span className="desk-limit-line" key={label}><span>{label}</span><i aria-hidden><i style={{width:(n==null?0:Math.max(0,Math.min(100,n*100/cap)))+'%'}}/></i><b>{n==null?'—':n+'%'}</b></span>)}
  </button>}/>
}
export function PhoneBattery({value}:{value?:BatteryState}){
 const pct=value?.level
 const charging=!!value?.charging
 const text=pct==null?'—':pct+'%'
 const label='Pin điện thoại '+text+(charging?' · đang sạc':'')
 return <span className={'desk-phone-battery'+(charging?' charging':pct!=null&&pct<=20?' low':'')} role="img" aria-label={label} title={label}>
  {charging&&<Zap/>}
  <svg viewBox="0 0 28 15" aria-hidden="true" className="battery-outline">
   <rect x=".8" y="1" width="23" height="13" rx="3.3" stroke="currentColor" strokeWidth="1.5" fill="none"/>
   <rect x="25.4" y="5" width="2" height="5" rx="1" fill="currentColor"/>
   {pct!=null&&<rect x="3" y="3.2" width={18.6*pct/100} height="8.6" rx="1.3" fill="currentColor"/>}
  </svg>{text}
 </span>
}
function CaptureButton({permission,access,scope,host,ticket,paidRevision,ready}:{
 permission:boolean;access:()=>void;scope:string;host?:string;ticket?:string;paidRevision:number;ready:()=>boolean
}){
 const id=useRef(''),used=useRef(''),timer=useRef(0)
 const [status,mark]=useState<'idle'|'saving'|'saved'|'error'>('idle')
 const [note,notify]=useState('')
 const sender=senderForPc(host)
 const finish=(ok:boolean,message:string)=>{
   id.current='';window.clearTimeout(timer.current)
   mark(ok?'saved':'error');notify(message)
   timer.current=window.setTimeout(()=>{mark('idle');notify('')},ok?2800:5000)
 }
 useEffect(()=>()=>{id.current='';window.clearTimeout(timer.current)},[])
 usePackets(p=>{
   if(!id.current||p.rid!==id.current||p.scope!==scope||p.host!==host||document.hidden)return
   if(p.kind==='monitorShotResult'||p.kind==='monitorError'){
      const ok=p.kind==='monitorShotResult'&&p.ok===true
      finish(ok,ok?'Đã lưu vào Screenshots trên PC':p.message||'PC chưa lưu được ảnh.')
   }
 })
 function capture(){
   if(!permission){access();return}
   if(!ticket||used.current===ticket||id.current||!ready())return
   window.clearTimeout(timer.current)
   const rid=id.current=uid()
   used.current=ticket;mark('saving');notify('')
   sender('monitorShot',{scope,rid,ticket,paidRevision})
   timer.current=window.setTimeout(()=>{
     if(id.current===rid)finish(false,'Chưa có xác nhận. Kiểm tra Screenshots trên PC.')
   },12000)
 }
 const busy=status==='saving'
 const Icon=busy?LoaderCircle:status==='saved'?Check:Camera
 return <>
  <button type="button" className={'desk-shot '+status} aria-busy={busy}
   aria-label={permission?'Chụp toàn màn hình PC':'Quản lý quyền chụp màn hình PC'} title={permission?'Lưu vào Screenshots trên PC':'Quản lý quyền chụp màn hình PC'}
   onClick={capture} disabled={permission&&(busy||!ticket||used.current===ticket)}>
   <Icon className={busy?'spin':''}/>{!permission&&<LockKeyhole className="shot-lock"/>}
  </button>
  {note&&<div className={'desk-shot-note '+status} role="status">{status==='saved'&&<Check/>}{note}</div>}
 </>
}
type QuickProps={access:()=>void;granted:boolean;audio?:Audio;busy:boolean;change:(c:Command)=>void;stale:boolean;capture?:ReactNode}
function quickWidgets(props:QuickProps){
 return {tools:<Mixer {...props}/>,speaker:<Mixer {...props} only="speaker"/>,mic:<Mixer {...props} only="mic"/>,capture:<Mixer {...props} only="capture"/>}
}
function Mixer({access,granted,audio:a,busy,change,stale,capture,only}:QuickProps&{only?:'speaker'|'mic'|'capture'}){
 return <section className="desk-mixer" aria-label="Âm thanh mặc định của Windows" aria-busy={busy}>
   <div className="desk-switches">
     {only!=='capture'&&(!granted?<button type="button" onClick={access} title="Quản lý quyền Âm thanh PC" aria-label={only?'Quản lý quyền '+(only==='mic'?'mic':'loa'):'Quản lý quyền'}>
        {only==='mic'?<Mic/>:only==='speaker'?<Volume2/>:<ShieldCheck/>}{only&&<LockKeyhole className="shot-lock"/>}</button>:
      (['speaker','mic'] as const).filter(key=>!only||only===key).map(key=>{
       const muted=a?.[key],isMic=key==='mic'
       const Icon=isMic?muted?MicOff:Mic:muted?VolumeX:Volume2
       const name=isMic?'Mic':'Loa'
       const label=muted==null?name+' chưa sẵn sàng':(muted?'Bật ':'Tắt ')+name.toLowerCase()+' PC'
       return <button type="button" key={key} disabled={busy||stale||muted==null} className={muted?'quiet':''}
         aria-pressed={muted===false} aria-label={label} title={label}
         onClick={()=>{if(a&&muted!=null)change({target:key,value:!muted,ticket:a.ticket})}}><Icon/></button>
      }))}
     {(!only||only==='capture')&&(capture||(only&&<button type="button" disabled aria-label="Cần cập nhật PC để chụp ảnh"><Camera/></button>))}
   </div>
 </section>
}

const viewQuery=window.matchMedia('(min-width: 515px) and (orientation: landscape)')
function watchOrientation(change:()=>void){
 viewQuery.addEventListener('change',change)
 return()=>viewQuery.removeEventListener('change',change)
}
function useOrientation():Orientation{
 return useSyncExternalStore(watchOrientation,()=>viewQuery.matches?'landscape':'portrait')
}

export function MonitorPage({phone,options,quota,shareQuota,full,expand,access,pending,chats,screen,board,save,editing,cancel,settings}:Props){
 const usage=useContext(DataAllowance)
 const [paid,accept]=useState(-1)
 const [visible,setVisible]=useState(!document.hidden)
 const [rotation,rotate]=useState('auto')
 const [now,tick]=useState(Date.now)
 const [sample,show]=useState<Sample>()
 const [points,plot]=useState<Point[]>([])
 const [battery,setBattery]=useState<BatteryState>()
 const [busy,block]=useState(false)
 const [problem,warn]=useState('')
 const [late,delay]=useState(false)
 const last=useRef(0),asked=useRef(0),readId=useRef(''),writeId=useRef(''),nativeVisible=useRef(true)
 const scope=options?.scope||''
 const design=safeDesign(options?.design)
 const orientation=useOrientation()
 const tiles=board[orientation]||defaultTiles(orientation,design.layout==='clock')
 const [track,setTrack]=useState<Track>()
 const musicId=useRef('')
 const colors=useMemo(()=>deskColors(design),[design.base,design.primary,design.secondary])
 const metered=phone.via!=='usb'&&usage?.metered!==false
 const approved=!metered||paid!==-1&&usage?.networkRevision===paid&&!usage?.paused
 const interval=metered?5000:board.saving?4000:phone.via==='remote'?2200:1000
 const has=(...ids:Widget[])=>tiles.some(t=>ids.includes(t.id))
 const metrics=!!options?.metrics&&has('cpu','ram','history','network','storage')
 const audio=!!options?.audio&&has('tools','speaker','mic')
 const screenshot=!!options?.screenshot&&has('tools','capture')
 const wantMusic=!!(visible&&approved&&options?.music&&options.metrics&&options.audio&&has('music'))
 const active=!!scope&&visible&&approved&&(metrics||audio||screenshot||wantMusic)
 const sender=senderForPc(phone.selected)
 const reset=()=>{
   readId.current='';writeId.current='';last.current=0;asked.current=0
   block(false);show(undefined);plot([]);delay(false);musicId.current='';setTrack(undefined)
 }
 function visibility(){
   const value=!document.hidden&&nativeVisible.current
   setVisible(value)
   if(!value){expand(false);accept(-1);reset()}
 }
 useEffect(()=>{
   document.addEventListener('visibilitychange',visibility)
   return()=>document.removeEventListener('visibilitychange',visibility)
 },[])
 useEffect(()=>{
   if(!full){rotate('auto');setBattery(undefined)}
   if(!scope||!visible||!approved){send('monitorDisplay',{full:false});return}
   sender('monitorDisplay',{scope,full,rotation,saving:board.saving,keepAwake:board.keepAwake})
 },[full,scope,rotation,visible,approved,board.saving,board.keepAwake])
 useEffect(()=>()=>send('monitorDisplay',{full:false}),[])
 useEffect(()=>{if(!wantMusic){musicId.current='';setTrack(undefined)}},[wantMusic])
 useEffect(()=>{
   if(!approved||!options)expand(false)
 },[approved,!!options])
 function pull(){
   if(!active||document.hidden||!nativeVisible.current)return
   const elapsed=performance.now()-asked.current
   if(writeId.current&&elapsed<5400)return
   if(writeId.current){writeId.current='';block(false);warn('PC chưa xác nhận âm thanh. Đang đọc lại.')}
   if(readId.current&&elapsed<Math.min(5000,interval*3))return
   const rid=readId.current=uid()
   asked.current=performance.now()
   musicId.current=wantMusic?rid:''
   sender('monitorRead',{scope,rid,metrics,audio,screenshot,music:wantMusic,paidRevision:metered?paid:-1})
 }
 const refresh=useRef(pull);refresh.current=pull
 useEffect(()=>{
   reset();warn('')
   if(!active)return
   const start=performance.now()
   refresh.current()
   const timer=window.setInterval(()=>{
      if(performance.now()-(last.current||start)>Math.max(5000,interval*2.5))delay(true)
      refresh.current()
   },interval)
   return()=>window.clearInterval(timer)
 },[scope,active,interval,metrics,audio,screenshot,paid])
 useEffect(()=>{
   if(!visible)return
   tick(Date.now())
   const timer=window.setInterval(()=>tick(Date.now()),board.saving?interval:1000)
   return()=>window.clearInterval(timer)
 },[visible,interval,board.saving])
 function change(c:Command){
   if(!active||!options?.audio||late||writeId.current||document.hidden||!nativeVisible.current||
     !c.ticket||sample?.audio?.ticket!==c.ticket||performance.now()-last.current>11000){warn('Âm thanh đã đổi. Hãy kiểm tra lại.');return}
   block(true);warn('');readId.current=''
   const rid=writeId.current=uid()
   asked.current=performance.now()
   sender('audioSet',{scope,rid,...c,metrics,screenshot,paidRevision:metered?paid:-1})
 }
 usePackets(p=>{
   if(p.kind==='monitorVisibility'){nativeVisible.current=!!p.visible;visibility();return}
   if(p.kind==='phoneBattery'){
     if(full&&visible&&nativeVisible.current&&!document.hidden&&p.scope===scope&&p.host==null)
       setBattery(Number.isInteger(p.level)&&p.level>=0&&p.level<=100?{level:p.level,charging:p.charging===true}:undefined)
     return
   }
   if(!active||!nativeVisible.current||document.hidden||p.host!==phone.selected||p.scope!==scope||!p.rid)return
   if(p.kind==='monitorMusic'){
     if(wantMusic&&p.rid===musicId.current){musicId.current='';setTrack(cleanTrack(p.music))}
     return
   }
   if(p.rid!==readId.current&&p.rid!==writeId.current)return
   const write=p.rid===writeId.current
   if(p.kind!=='monitorError'&&p.kind!=='monitorSample')return
   if(write){writeId.current='';block(false)}else readId.current=''
   if(p.kind==='monitorError'){
     warn(p.message||'PC chưa phản hồi.')
     if(write)show(old=>({...old,audio:undefined}))
     return
   }
   if(write||p.problem||late)warn(p.problem||'')
   const v:Vitals|undefined=metrics?p.vitals:undefined
   const at=last.current=performance.now()
   delay(false)
   show({vitals:v,audio:audio?p.audio:undefined,shotTicket:screenshot?p.shotTicket:undefined})
   if(v)plot(prev=>{
     if(prev.length&&at-prev[prev.length-1].time<600)return prev
     return [...prev.filter(pt=>at-pt.time<60000).slice(-59),{time:at,cpu:v.cpu,ram:ram(v)}]
   })
 })
 const retry=()=>{warn('');refresh.current()}
 const live=!!sample&&!late
 const rtt=phone.stats?.rtt
 const title=phone.alias||phone.host||'Máy tính'
 const canExpand=!!scope&&approved&&visible
 const capture=canExpand&&typeof options?.screenshot==='boolean'?<CaptureButton
   key={String(options.screenshot)+':'+paid+':'+interval} permission={options.screenshot} access={access} scope={scope} host={phone.selected}
   ticket={live?sample?.shotTicket:undefined} paidRevision={metered?paid:-1}
   ready={()=>active&&!late&&!document.hidden&&nativeVisible.current&&performance.now()-last.current<11000}/>:null
 const flip=()=>rotate(window.innerWidth>window.innerHeight?'portrait':'landscape')
 const contents={
   ...metricWidgets(options?.metrics?sample?.vitals:undefined,points,!options?.metrics,design.layout,now,board.saving),
   quota:<Limits quota={quota} enabled={shareQuota}/>,
   music:<MusicCard style={board.style} song={wantMusic?track:undefined} now={now} options={options} late={late} open={settings} choose={style=>save({...board,style})}/>,
   ...quickWidgets({access,granted:!!options?.audio,audio:sample?.audio,change,busy,stale:!live,capture})
 }
 return <div className={'desk-scroll scroll face-'+design.layout+(full?' desk-full':'')+(board.saving?' saving':'')+(editing?' editing':'')} style={colors.style}>
  <main className="desk-page" aria-label="Theo dõi PC">
   {editing&&canExpand?<GridEditor initial={board} orientation={orientation} clock={design.layout==='clock'} save={save} cancel={cancel}
      flip={full?flip:undefined} contents={contents} preview={style=><MusicCard style={style} song={wantMusic?track:undefined} now={now} options={options} late={late}/>}/>:<>
   <header className="desk-head">
    <div className="desk-host"><strong><i className={live?'live':''}/>{title}</strong>
     <span>{board.saving&&<Leaf aria-label="Tiết kiệm pin"/>}{late?'Chậm cập nhật':transport(phone.via)+(rtt!=null?' · '+ms(rtt)+' ms':'')}{metered&&approved?' · 5 s':''}</span></div>
    {!tiles.some(t=>t.id==='clock')&&<time>{board.saving?time(now).slice(0,5):time(now)}</time>}
    {pending>0&&<IconButton label="Codex cần phản hồi" className="desk-attention" onClick={chats}><MessageCircleQuestion/></IconButton>}
    {screen&&typeof options?.screen==='boolean'&&<IconButton label="Màn hình PC" className="desk-screen" onClick={screen}><MonitorPlay/></IconButton>}
    <IconButton label="Cài đặt Theo dõi PC" onClick={settings}><LayoutGrid/></IconButton>
    {full&&<IconButton label="Xoay màn hình" onClick={flip}><RotateCw/></IconButton>}
    {canExpand&&<IconButton label={full?'Thoát toàn màn hình':'Toàn màn hình'} onClick={()=>expand(!full)}>{full?<Minimize/>:<Maximize/>}</IconButton>}
    {full&&<PhoneBattery value={battery}/>}
   </header>
   {!options?<div className="desk-hint"><MonitorDot/><strong>Chưa có thông số PC</strong><p>Cập nhật Umi Link trên máy tính lên 1.10.0 trở lên rồi kết nối lại.</p></div>:
    !approved?<div className="desk-hint"><Signal/><strong>{!usage?'Đang kiểm tra mạng…':usage.paused?'Đã đạt giới hạn dữ liệu':'Bạn đang dùng mạng tính phí'}</strong>
     {usage&&<p>{usage.paused?'Dùng USB hoặc Wi-Fi không tính phí để tiếp tục.':'Chỉ cập nhật 5 giây một lần trong lần xem này. Bạn có thể đặt hạn mức trong Cài đặt → Dữ liệu di động.'}</p>}
     {usage&&!usage.paused&&usage.networkRevision!=null&&<Button className="primary" onClick={()=>accept(usage.networkRevision!)}>Cho phép lần này</Button>}
    </div>:<>
    <MonitorGrid tiles={tiles} orientation={orientation} contents={contents}/>
    {(problem||late)&&<button className="desk-problem" onClick={retry} role="alert"><RefreshCw/>{problem||'Đang chờ thông số mới. Chạm để thử lại.'}</button>}
    </>}
   </>}
  </main>
 </div>
}

// The Windows editor reuses the phone's actual components. A fixed, clearly
// identified preview never registers a live sensor request or a remote action.
const example:Vitals={cpu:37,memory:32768,available:12800,drive:488280,free:161792,down:5800000,up:612000,battery:null,mains:true,uptime:22842}
const series:Point[]=Array.from({length:60},(_,i)=>({time:(i+1)*1000,
 cpu:36+Math.sin(i*.55)*9+Math.sin(i*.28)*10+Math.cos(i*1.93)*8+(i%17===0?18:0),
 ram:59+Math.sin(i*.2)*2+Math.cos(i*.45)*1.8}))
const exampleQuota:Quota={source:'pool',available:true,members:8,loaded:8,five:653,week:586,speed:36.8,speedAt:0,updated:0,message:'',accounts:[]}
export function MonitorPreview({design,portrait}:{design:DeskDesign;portrait:boolean}){
 const colors=deskColors(design)
 const at=new Date(2026,0,1,10,24,36).getTime()
 const orientation=portrait?'portrait':'landscape'
 return <div className={'desk-preview-box'+(portrait?' portrait':'')}>
   <div className={'desk-preview desk-scroll desk-full saving face-'+design.layout} style={colors.style} inert aria-hidden>
    <div className="desk-page">
     <div className="desk-head"><div className="desk-host"><strong><i className="live"/>Studio</strong><span>Wi-Fi · 3,2 ms</span></div>
     {design.layout!=='clock'&&<time>{time(at).slice(0,5)}</time>}
     <span className="icon-btn"><LayoutGrid/></span><span className="icon-btn"><RotateCw/></span><span className="icon-btn"><Minimize/></span><PhoneBattery value={{level:82,charging:false}}/></div>
     <MonitorGrid tiles={defaultTiles(orientation,design.layout==='clock')} orientation={orientation} contents={{
       ...metricWidgets(example,series,false,design.layout,at,true),
       quota:<Limits quota={exampleQuota} enabled/>,
       music:<MusicCard style="vinyl" now={at} song={{state:'playing',title:'Phía bên kia đồi',artist:'Umi Studio',at,position:82,duration:207}}/>,
       ...quickWidgets({access:()=>{},granted:true,audio:{speaker:false,mic:true,volume:65,ticket:''},change:()=>{},busy:false,stale:false,
         capture:<button type="button" className="desk-shot"><Camera/></button>})
     }}/>
    </div>
   </div>
 </div>
}
