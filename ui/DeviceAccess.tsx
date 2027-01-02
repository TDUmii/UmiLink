import {useEffect,useState} from 'react'
import {BatteryCharging,BellRing,CheckCircle2,KeyRound,LockKeyhole,Radio,RefreshCw,ShieldCheck,Smartphone,Wifi} from 'lucide-react'
import {GroupTitle,Row,Sheet,Switch} from './Shared'
import {send,usePackets,type Alerts,type Phone} from './link'

type DeviceInfo={android:string;xiaomi:boolean;secure:boolean;battery:boolean;restricted:boolean;appLock:boolean}
const action=(action:string)=>send('deviceTools',{action})
const label=(s:string,ok:boolean=false)=><span className={'access-flag'+(ok?' good':'')}>{ok&&<CheckCircle2/>}{s}</span>
export function useDeviceStatus(){
 const [status,set]=useState<DeviceInfo>()
 usePackets(p=>{if(p.kind==='deviceStatus')set(p as unknown as DeviceInfo)})
 return status
}
export function DevicePanel({phone:p,info,alerts,close}:{phone:Phone;info?:DeviceInfo;alerts:Alerts;close:()=>void}){
 useEffect(()=>{action('status')},[])
 const linked=p.status==='online'
 const allowed=alerts.granted
 const needsBattery=info?.restricted||!info?.battery
 return <Sheet title="Quyền và kết nối nền" close={close} icon={<ShieldCheck/>}>
  <div className="access-panel">
   <div className="access-summary"><span><Smartphone/>{info?.android?'Android '+info.android:'Android'}</span>{label('Chat cơ bản',true)}</div>
   <p>Để nhận câu hỏi và kết quả khi dùng ứng dụng khác, hãy bật kết nối nền và cho phép thông báo.</p>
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
  </div>
 </Sheet>
}
