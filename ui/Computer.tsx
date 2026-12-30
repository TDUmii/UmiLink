import {Camera,MonitorPlay,SquareTerminal,Volume2} from 'lucide-react'
import {TerminalSheet} from './Terminal'
import {createContext,useContext,useEffect,useRef,useState} from 'react'
import {AlarmClock,Ban,Check,ChevronRight,Cloud,Ellipsis,Fingerprint,Globe2,KeyRound,LoaderCircle,LockKeyhole,Moon,PlugZap,Power,RefreshCw,RotateCw,ShieldCheck,Smartphone,Timer,Wifi} from 'lucide-react'
import {Button,CopyLine,Dot,ErrorBox,IconButton,Row,Sheet,Switch} from './Shared'
import {send,uid,usePackets,type Controls,type Countdown,type PC,type Phone,type PowerAction,type Trusted} from './link'

const actions=[
 {key:'lock',label:'Khóa máy',icon:LockKeyhole,seconds:5,detail:'Cần đăng nhập Windows để dùng lại máy.'},
 {key:'sleep',label:'Ngủ',icon:Moon,seconds:15,detail:'Kết nối sẽ ngắt cho đến khi PC thức dậy.'},
 {key:'restart',label:'Khởi động lại',icon:RotateCw,seconds:30,detail:'Hãy lưu công việc. Mở lại Umi Link sau khi đăng nhập Windows.'},
 {key:'shutdown',label:'Tắt máy',icon:Power,seconds:30,detail:'Hãy lưu công việc. Bạn cần bật PC tại chỗ để kết nối lại.'}
] as const
export const PowerMenu=createContext<()=>void>(()=>{})
export function PowerShortcut(){
 const open=useContext(PowerMenu)
 return <IconButton label="Nguồn PC" onClick={open}><Power/></IconButton>
}
export function PowerBanner({pending,desktop=false}:{pending:Countdown;desktop?:boolean}){
 const due=useRef(performance.now()+pending.remain)
 const [now,setNow]=useState(performance.now())
 useEffect(()=>{due.current=performance.now()+pending.remain;setNow(performance.now())},[pending.remain,pending.action])
 useEffect(()=>{const timer=setInterval(()=>setNow(performance.now()),250);return()=>clearInterval(timer)},[])
 const seconds=Math.max(0,Math.ceil((due.current-now)/1000))
 const label=actions.find(a=>a.key===pending.action)?.label
 return <div role="alert" className={'power-banner '+pending.action}>
   <Timer/><div className="grow"><b>{label} {seconds>0?'sau '+seconds+' giây':'đang thực hiện'}</b>{desktop&&<span> · {pending.name}</span>}</div>
   {(desktop||pending.mine!==false)&&<Button onClick={()=>send(desktop?'cancelPower':'powerCancel',{rid:uid()})}><Ban/>Hủy lệnh</Button>}
 </div>
}
export function PowerPanel({phone,controls,close,busy}:{phone:Phone;controls?:Controls;close:()=>void;busy:boolean}){
 const [choice,choose]=useState<PowerAction>()
 const [rid,waiting]=useState('')
 const [problem,setProblem]=useState('')
 const action=actions.find(a=>a.key===choice)
 const unlocked=!!(controls?.power&&controls.registered)
 usePackets(p=>{
  if(p.kind==='powerError'&&p.rid===rid){setProblem(p.message);waiting('')}
  if(p.kind==='powerAck'&&p.rid===rid)close()
 })
 useEffect(()=>{if(!rid)return;const id=setTimeout(()=>{waiting('');setProblem('Xác nhận đã hết hạn.')},62000);return()=>clearTimeout(id)},[rid])
 useEffect(()=>{if(!unlocked){choose(undefined);waiting('')}},[unlocked])
 const request=()=>{if(!action||rid||!unlocked)return;const key=uid();waiting(key);setProblem('');send('powerRequest',{rid:key,action:action.key})}
 const leave=()=>{if(rid)send('dismissPower',{rid});close()}
 const blocked=busy&&choice!=='lock'
 return <Sheet title={action?action.label+'?':'Nguồn PC'} icon={action?<action.icon/>:<Power/>} close={leave}>
  <div className="power-target"><span className="power-live"><Dot/>{phone.host||'Máy tính'}</span><ShieldCheck/></div>
  {!unlocked?<div className="power-info"><KeyRound/><p>{!controls?'Mở Umi Link 1.3 trở lên trên PC.':!controls.power?'Trên PC, vào Thiết bị và bật Nguồn PC cho điện thoại này.':'Đặt mã khóa Android rồi kết nối qua USB hoặc Wi-Fi để đăng ký xác thực.'}</p></div>:
   !action?<><div className="power-options">{actions.map(({key,label,icon:Icon,seconds})=>
    <button type="button" key={key} disabled={busy&&key!=='lock'} className={'power-item '+key} onClick={()=>{setProblem('');choose(key)}}>
     <span><Icon/></span><b>{label}</b><small>{seconds} s</small><ChevronRight/>
    </button>)}</div>
    {busy&&<p className="power-help">Chờ tác vụ Codex kết thúc để ngủ, khởi động lại hoặc tắt máy.</p>}</>:
   <>
    <div className="power-explain"><p>{action.detail}</p><div><AlarmClock/>Có {action.seconds} giây để hủy sau khi xác thực.</div></div>
    {blocked&&<ErrorBox text="Đang có tác vụ Codex trên PC."/>}
    {problem&&<ErrorBox text={problem}/>}
    <div className="sheet-buttons power-choice">
     <Button onClick={()=>{if(rid)leave();else choose(undefined)}}>{rid?'Hủy':'Quay lại'}</Button>
     <Button className={choice==='shutdown'||choice==='restart'?'danger':'primary'} disabled={!!rid||blocked} onClick={request}>
      {rid?<LoaderCircle className="spin"/>:<Fingerprint/>}{rid?'Đang chờ…':'Xác thực'}
     </Button>
    </div>
   </>}
 </Sheet>
}
export function DeviceRights({device:d,terminalOnline}:{device:Trusted;terminalOnline?:boolean}){
 const [shell,showTerminal]=useState(false)
 const [confirmChat,askChat]=useState(false)
 const [confirmScreen,askScreen]=useState(false)
 const permit=(key:string,value:boolean)=>send('devicePolicy',{kid:d.kid,key,value})
 const paused=(key:NonNullable<Trusted['held']>[number])=>d.held?.includes(key)
 const held=(key:NonNullable<Trusted['held']>[number])=>paused(key)?<small className="right-held">Tạm tắt ở điện thoại</small>:null
 return <div className="device-rights">
  <div><Globe2/><span>Internet{held('internet')}</span><Switch label={'Internet · '+d.name} value={!!d.internet||!!paused('internet')} set={v=>permit('internet',v)}/></div>
  <div><Volume2/><span>Âm thanh PC{held('audio')}</span><Switch label={'Âm thanh PC · '+d.name} value={!!d.audio||!!paused('audio')} set={v=>permit('audio',v)}/></div>
  <div><Camera/><span>Chụp màn hình PC{held('screenshot')}</span><Switch label={'Chụp màn hình PC · '+d.name} value={!!d.screenshot||!!paused('screenshot')} set={v=>permit('screenshot',v)}/></div>
  <div><MonitorPlay/><span>Màn hình PC{held('screen')}</span><Switch label={'Màn hình PC · '+d.name} value={!!d.screen||!!paused('screen')} set={v=>v?askScreen(true):permit('screen',false)}/></div>
  {confirmScreen&&<Sheet title="Cho phép điều khiển màn hình?" icon={<MonitorPlay/>} close={()=>askScreen(false)}>
   <p><b>{d.name}</b> có thể xem nội dung riêng tư, nhấp chuột và nhập chữ vào ứng dụng trên PC qua mạng nội bộ hoặc USB. Quyền này có hiệu lực đến khi bạn tắt.</p>
   <p>PC luôn hiện tên thiết bị và nút Dừng trong phiên. Chỉ cấp quyền cho điện thoại bạn tin cậy.</p>
   <div className="sheet-buttons"><Button onClick={()=>askScreen(false)}>Hủy</Button><Button className="primary" onClick={()=>{permit('screen',true);askScreen(false)}}>Cho phép thiết bị này</Button></div>
  </Sheet>}
  <div><Power/><span>Nguồn PC{held('power')}</span><Switch label={'Nguồn PC · '+d.name} value={!!d.power||!!paused('power')} set={v=>permit('power',v)}/></div>
  <div><ShieldCheck/><span>Toàn quyền Codex{held('desktopChat')}</span><Switch label={'Toàn quyền Codex · '+d.name} value={!!d.desktopChat||!!paused('desktopChat')} set={v=>v?askChat(true):permit('desktopChat',false)}/></div>
  <div><SquareTerminal/><span>Terminal{held('terminal')}</span><Switch label={'Terminal · '+d.name} value={!!d.terminal||!!paused('terminal')} set={v=>permit('terminal',v)}/></div>
  {d.terminal&&terminalOnline&&<button className="terminal-request" onClick={()=>showTerminal(true)}><SquareTerminal/>Chạy trên Android<ChevronRight/></button>}
  {shell&&terminalOnline&&d.terminal&&<TerminalSheet name={d.name} kid={d.kid} enabled close={()=>showTerminal(false)}/>}
  {confirmChat&&<Sheet title="Cho phép dùng Codex trên PC?" icon={<ShieldCheck/>} close={()=>askChat(false)}>
   <p><b>{d.name}</b> có thể gửi ngay, hẹn giờ, lưu trữ, khôi phục và xóa các cuộc trò chuyện đã chia sẻ, kể cả qua Internet khi được cấp quyền.</p>
   <p>Codex Desktop dùng quyền của phiên trên PC. Thiết bị này có thể yêu cầu chạy lệnh và sửa tệp ngoài thư mục dự án khi PC đang ở chế độ toàn quyền.</p>
   <div className="sheet-buttons"><Button onClick={()=>askChat(false)}>Hủy</Button><Button className="primary" onClick={()=>{permit('desktopChat',true);askChat(false)}}>Cho phép thiết bị này</Button></div>
  </Sheet>}
  {d.internet&&d.provisioned===false&&<span className="power-ready"><Wifi/>Đăng ký qua USB hoặc Wi-Fi</span>}
  {d.power&&<span className={'power-ready '+(d.registered?'ok':'')}>{d.registered?<><Fingerprint/>Đã đăng ký</>:<><Wifi/>Cần USB hoặc Wi-Fi</>}</span>}
 </div>
}
const phases:Record<string,string>={off:'Đã tắt',starting:'Đang mở',download:'Đang tải đường hầm',checking:'Đang kiểm tra',ready:'Sẵn sàng',retry:'Đang thử lại'}
function remoteState(pc:PC){
 const r=pc.remote
 if(pc.paused)return 'Tạm dừng'
 if(!r?.internet)return phases.off
 if(!pc.paired.some(d=>d.internet))return 'Chưa cấp quyền'
 if(!pc.paired.some(d=>d.internet&&d.provisioned!==false))return 'Chờ đăng ký qua USB hoặc Wi-Fi'
 if(r.tunnel?.phase==='checking'&&r.tunnel.problem&&!r.fixedHost)return 'Chờ tên miền'
 return phases[r.tunnel?.phase]||phases.starting
}
export function InternetRow({pc,open}:{pc:PC;open:(enable:boolean)=>void}){
 const r=pc.remote
 if(!r)return null
 return <Row icon={<Globe2/>} color={r.tunnel?.phase==='ready'?'green':'violet'} title="Internet" sub={remoteState(pc)}
  end={<><IconButton label="Tùy chọn Internet" onClick={()=>open(false)}><Ellipsis/></IconButton>
   <Switch label="Kết nối Internet" disabled={pc.paused} value={r.internet&&!pc.paused}
    set={enabled=>enabled?open(true):send('internet',{enabled,fixedHost:r.fixedHost,locate:r.locate})}/></>}/>
}
export function InternetSheet({pc,close,devices,enableOnOpen}:{pc:PC;close:()=>void;devices:()=>void;enableOnOpen:boolean}){
 const r=pc.remote!
 const gateway=r.tunnel
 const [fixed,useFixed]=useState(!!r.fixedHost),[domain,edit]=useState(r.fixedHost),[locate,setLocate]=useState(r.locate)
 const [enabled,enable]=useState(enableOnOpen||r.internet)
 const allowed=pc.paired.filter(d=>d.internet)
 const [info,more]=useState(false),[reset,confirmReset]=useState(false),[showAddress,reveal]=useState(false)
 const normalized=domain.trim().toLowerCase()
 const valid=!fixed||normalized.length<=253&&/^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$/.test(normalized)&&!/(?:\.local|\.internal|\.localhost|\.invalid)$/.test(normalized)
 const waiting=enabled&&!allowed.length
 const commit=()=>{if(!valid||waiting)return;send('internet',{enabled,fixedHost:fixed?normalized:'',locate});close()}
 return <Sheet title="Kết nối Internet" icon={<Globe2/>} close={close}>
   <div className="internet-status">
    <div className="flex across"><span><Dot on={gateway?.phase==='ready'} pulse={gateway?.phase==='checking'}/>{remoteState(pc)}</span>
     {r.internet&&gateway?.phase!=='off'&&<IconButton label="Tạo lại đường hầm" onClick={()=>confirmReset(true)}><RefreshCw/></IconButton>}</div>
    {gateway?.domain&&<div className="address-gate"><button type="button" className="text-link" onClick={()=>reveal(!showAddress)}>{showAddress?'Ẩn địa chỉ':'Hiện địa chỉ'}</button>{showAddress&&<CopyLine text={gateway.domain}/>}</div>}
    {gateway?.problem&&<div className="fine">{gateway.problem}</div>}
    {gateway?.phase==='checking'&&!r.fixedHost&&<div className="fine">Có thể mất vài phút. USB và Wi-Fi vẫn dùng được.</div>}
    {gateway?.directory==='error'&&<div className="fine">Chưa gửi được địa chỉ mới. Bạn có thể sao chép thủ công.</div>}
    {gateway?.directory==='synced'&&<div className="route-synced"><Check/>Đã đồng bộ địa chỉ mã hóa</div>}
   </div>
   {reset&&<div className="route-reset">
    <p>{r.fixedHost?'Tạo lại sẽ ngắt các phiên Internet hiện tại.':'Tạo lại sẽ ngắt các phiên Internet và đổi địa chỉ. Tên miền mới có thể cần vài phút để hoạt động.'}</p>
    <div className="sheet-buttons"><Button className="thin" onClick={()=>confirmReset(false)}>Giữ kết nối</Button>
     <Button className="thin danger" onClick={()=>{confirmReset(false);send('retryTunnel')}}>Tạo lại</Button></div>
   </div>}
   <Row icon={<PlugZap/>} color="violet" title="Tự bật khi mở Umi Link" end={<Switch label="Tự bật khi mở Umi Link" value={enabled} set={enable}/>}/>
   <Row icon={<Smartphone/>} title="Điện thoại được phép" action={devices} end={<span className="allowed-count">{allowed.length}<ChevronRight/></span>}/>
   {waiting&&<div className="require-rights">Bật quyền Internet cho điện thoại trong mục Thiết bị.</div>}
   <div className="segments route-kind">{['Địa chỉ nhanh','Tên miền riêng'].map((label,i)=><button key={label} type="button" aria-pressed={fixed===!!i} onClick={()=>useFixed(!!i)}>{label}</button>)}</div>
   {fixed?<><input type="text" className="field" aria-label="Tên miền riêng" value={domain} onChange={e=>edit(e.target.value)} placeholder="link.example.com" autoCapitalize="off" spellCheck={false}/>
    <div className="fine">Trỏ Cloudflare Tunnel của bạn tới <b className="mono">tcp://127.0.0.1:{gateway?.managedPort||42764}</b>.</div>
    {!valid&&!!domain&&<ErrorBox text="Chỉ nhập tên miền, không kèm cổng hay đường dẫn."/>}</>:
    <Row icon={<Cloud/>} title="Tự tìm địa chỉ mới" end={<Switch label="Tự tìm địa chỉ mới" value={locate} set={setLocate}/>}/>}
   <button type="button" className="route-help" aria-expanded={info} onClick={()=>more(!info)}><ShieldCheck/>Bảo mật và cách hoạt động<ChevronRight/></button>
   {info&&<div className="route-info">
    <p>Đăng ký khóa riêng qua USB hoặc Wi-Fi. Mỗi phiên Internet đều kiểm tra chứng chỉ hai bên và yêu cầu điện thoại chứng minh có khóa. Hủy ghép để ngắt và thu hồi quyền.</p>
    {!fixed&&<p>Địa chỉ Cloudflare dùng thử thay đổi khi mở lại ứng dụng và có thể mất vài phút để hoạt động. {locate?'ntfy.sh nhận địa chỉ đã mã hóa. Dịch vụ trung gian vẫn thấy IP và thời điểm kết nối.':'Nếu ở xa, bạn cần nhập lại địa chỉ mới.'}</p>}
    <p>USB và Wi-Fi được ưu tiên trong chế độ Tự động. Nội dung được mã hóa giữa hai thiết bị.</p></div>}
   <div className="sheet-buttons"><Button onClick={close}>Hủy</Button>{waiting?<Button className="primary" onClick={devices}>Chọn điện thoại</Button>:<Button className="primary" disabled={!valid} onClick={commit}><Check/>Lưu</Button>}</div>
 </Sheet>
}
