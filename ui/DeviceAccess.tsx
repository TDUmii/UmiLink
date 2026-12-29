import {useEffect,useState} from 'react'
import {Accessibility,BatteryCharging,BellRing,ChevronRight,CheckCircle2,KeyRound,LoaderCircle,LockKeyhole,MonitorSmartphone,Radio,RefreshCw,ShieldCheck,Smartphone,TerminalSquare,Wifi} from 'lucide-react'
import {Button,GroupTitle,Row,Sheet,Switch} from './Shared'
import {send,usePackets,type Alerts,type Phone} from './link'

type DeviceInfo={android:string;xiaomi:boolean;secure:boolean;battery:boolean;restricted:boolean;touch:boolean;casting:boolean;appLock:boolean;root:string;backgroundPolicy:string;idle:string}
const action=(action:string)=>send('deviceTools',{action})
const label=(s:string,ok:boolean=false)=><span className={'access-flag'+(ok?' good':'')}>{ok&&<CheckCircle2/>}{s}</span>
export function useDeviceStatus(){
 const [status,set]=useState<DeviceInfo>()
 usePackets(p=>{if(p.kind==='deviceStatus')set(p as unknown as DeviceInfo)})
 return status
}
export function DevicePanel({phone:p,info,alerts,close,touch}:{phone:Phone;info?:DeviceInfo;alerts:Alerts;close:()=>void;touch:()=>void}){
 useEffect(()=>{action('status')},[])
 const linked=p.status==='online'
 const allowed=alerts.granted
 const testing=info?.root==='checking'
 const checked=info?.root==='granted'
 const policy=info?.backgroundPolicy
 const needsBattery=info?.restricted||!info?.battery
 return <Sheet title="Quyền và kết nối nền" close={close} icon={<ShieldCheck/>}>
  <div className="access-panel">
   <div className="access-summary"><span><Smartphone/>{info?.android?'Android '+info.android:'Android'}</span>{label('Chat cơ bản',true)}</div>
   <p>Chat qua Wi-Fi hoặc Internet dùng được mà không cần root, gỡ lỗi USB hay Trợ năng.</p>
   <GroupTitle extra={<button className="text-link" onClick={()=>action('status')}><RefreshCw/>Kiểm tra</button>}>Chạy nền</GroupTitle>
   <Row icon={<Radio/>} title="Giữ kết nối nền" color="green" sub={alerts.running?'Đang hoạt động':alerts.background&&!allowed?'Cần cấp quyền thông báo':alerts.background&&!linked?'Chờ kết nối PC':undefined}
    end={<Switch label="Giữ kết nối nền" value={!!alerts.background} set={value=>send('background',{value})}/>}/>
   <Row icon={<BellRing/>} title="Thông báo" action={()=>send('alertPermission')} end={label(allowed?'Đã cấp':'Tùy chọn',allowed)}/>
   <Row icon={<BatteryCharging/>} title="Pin" sub={info?.restricted?'Android đang giới hạn chạy nền':undefined}
    action={()=>action(info?.restricted?'details':'battery')} end={label(needsBattery?'Xem cài đặt':'Không giới hạn',!needsBattery)}/>
   {info?.xiaomi&&<Row icon={<Wifi/>} title="Tự khởi chạy Xiaomi" action={()=>action('autoStart')}/>}
   <GroupTitle>Riêng tư</GroupTitle>
   <Row icon={<LockKeyhole/>} title="Khóa Umi Link" sub={info?.appLock?'Ẩn trong đa nhiệm và chặn chụp màn hình':undefined}
    end={<Switch label="Khóa Umi Link" value={!!info?.appLock} set={()=>action('appLock')}/>}/>
   <Row icon={<KeyRound/>} title="Khóa màn hình" action={()=>action('lock')} end={label(info?.secure?'Đã đặt':'Thiết lập',!!info?.secure)}/>
   <GroupTitle>Chiếu và điều khiển</GroupTitle>
   <Row icon={<MonitorSmartphone/>} title="Chiếu màn hình" end={label(info?.casting?'Đang chiếu':'Xác nhận mỗi lần',!!info?.casting)}/>
   <Row icon={<Accessibility/>} title="Chạm và vuốt" color="violet" action={touch} end={<span className="remote-link-state">{info?.touch?'Đã bật':'Tùy chọn'}<ChevronRight/></span>}/>
   <details className="advanced-info"><summary><TerminalSquare/>Máy đã root<ChevronRight/></summary>
    <p>Chỉ đọc trạng thái nền trên điện thoại này. Không thay đổi quyền hoặc cho PC chạy lệnh root.</p>
    {checked&&<div className="access-facts"><span>Quyền root <b>Đã xác nhận</b></span><span>Chạy nền <b>{policy==='allow'?'Cho phép':policy==='restricted'?'Bị giới hạn':'Theo hệ thống'}</b></span><span>Chế độ ngủ <b>{info.idle==='ACTIVE'?'Đang thức':info.idle==='unknown'?'Chưa rõ':info.idle}</b></span></div>}
    {info&&['denied','unavailable'].includes(info.root)&&<p>Không có quyền root hoặc bạn đã hủy. Các tính năng thông thường vẫn dùng được.</p>}
    <Button className="full" disabled={testing} onClick={()=>action('checkRoot')}>{testing?<LoaderCircle className="spin"/>:<TerminalSquare/>}Kiểm tra bằng root</Button>
   </details>
  </div>
 </Sheet>
}
