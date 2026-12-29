import {createContext,useContext,useEffect,useRef,useState} from 'react'
import {Check,ChevronRight,LoaderCircle,Signal,Wifi,X} from 'lucide-react'
import {Button,IconButton,Row,Sheet,Switch} from './Shared'
import {date,send,usePackets} from './link'
import './data-usage.css'

export type Usage={networkRevision?:number;used:number;limitMb:number;period:string;resetAt:number;metered:boolean;paused:boolean;warning:boolean}
export const DataAllowance=createContext<Usage|undefined>(undefined)
const presets=[100,500,1000,2000]
const number=(value:number)=>value.toLocaleString('vi-VN',{maximumFractionDigits:2})
function amount(bytes:number){
 if(!bytes)return '0 MB'
 if(bytes<10000)return '< 0,01 MB'
 return bytes>=1e9?number(bytes/1e9)+' GB':number(bytes/1e6)+' MB'
}
const cap=(mb:number)=>mb>=1000&&mb%1000===0?number(mb/1000)+' GB':number(mb)+' MB'
export function usageText(u?:Usage){
 return u?u.paused?'Đã tạm dừng':amount(u.used)+(u.limitMb?' / '+cap(u.limitMb):''):undefined
}
export function UsageBanner({u,open,usb}:{u:Usage;open:()=>void;usb:boolean}){
 const [dismiss,hide]=useState('')
 const key=u.period+'-'+u.limitMb
 if(usb||!u.metered||!u.limitMb||!u.warning||(!u.paused&&dismiss===key))return null
 return <div className={'usage-banner'+(u.paused?' stop':'')}>
   <button type="button" onClick={open}><Signal/><span>{u.paused?'Đã tạm dừng mạng tính phí':'Đã dùng '+Math.min(99,Math.floor(100*u.used/(u.limitMb*1e6)))+'% ngân sách'}<small>{amount(u.used)} / {cap(u.limitMb)}</small></span><ChevronRight/></button>
   {!u.paused&&<IconButton label="Ẩn cảnh báo dung lượng" onClick={()=>hide(key)}><X/></IconButton>}
 </div>
}
export function DataUsageSheet({close}:{close:()=>void}){
 const usage=useContext(DataAllowance)
 useEffect(()=>send('dataUsage'),[])
 return <Sheet title="Dữ liệu di động" icon={<Signal/>} close={close}>
   {usage?<UsageForm u={usage} close={close}/>:<div className="loader"><LoaderCircle className="spin"/>Đang đọc dung lượng…</div>}
 </Sheet>
}
function UsageForm({u,close}:{u:Usage;close:()=>void}){
 const initial=u.limitMb||500
 const [enabled,toggle]=useState(!!u.limitMb)
 const [unit,setUnit]=useState(initial%1000===0?1000:1)
 const [input,edit]=useState(String(initial/unit))
 const [busy,wait]=useState(false),[error,warn]=useState('')
 const pending=useRef<number|null>(null),timer=useRef(0)
 const value=input.trim().replace(',','.')
 const proposal=Number(value)*unit
 const mb=enabled?Math.round(proposal):0
 const valid=!enabled||/^\d{1,6}(?:\.\d{1,3})?$/.test(value)&&Math.abs(proposal-mb)<0.00001&&mb>=1&&mb<=100000
 const percent=u.limitMb?Math.min(100,100*u.used/(1e6*u.limitMb)):0
 function apply(){
   if(!valid||busy||mb===u.limitMb)return
   pending.current=mb;warn('');wait(true)
   timer.current=window.setTimeout(()=>{pending.current=null;wait(false);warn('Chưa lưu được. Thử lại khi điện thoại đã mở khóa.')},5000)
   send('dataCap',{limitMb:mb})
 }
 usePackets(p=>{if(p.kind==='dataUsage'&&pending.current!==null&&p.limitMb===pending.current){pending.current=null;clearTimeout(timer.current);close()}})
 useEffect(()=>()=>clearTimeout(timer.current),[])
 const next=enabled&&valid&&mb*1e6-u.used<16384
 return <div className="usage-form">
   <section className={'usage-meter'+(u.warning?' warn':'')+(u.paused?' stop':'')}>
     <div className="usage-caption"><span>Đã dùng tháng này</span>{u.metered?<Signal/>:<Wifi/>}</div>
     <div className="usage-total"><strong>{amount(u.used)}</strong>{u.limitMb>0&&<span>/ {cap(u.limitMb)}</span>}</div>
     {u.limitMb>0&&<progress max={100} value={percent} aria-label="Ngân sách đã dùng"/>}
     <div className="usage-caption">{u.limitMb>0&&<b>{u.paused?'Đã tạm dừng':'Còn '+amount(Math.max(0,u.limitMb*1e6-u.used))}</b>}<span>Đặt lại {date(u.resetAt).slice(0,5)}</span></div>
   </section>
   <div className="usage-toggle"><Row icon={<Signal/>} title="Giới hạn theo tháng" end={<Switch label="Giới hạn theo tháng" disabled={busy} value={enabled} set={toggle}/>}/></div>
   {enabled&&<>
     <div className="usage-presets">{presets.map(v=><button key={v} type="button" disabled={busy} aria-pressed={valid&&v===mb} onClick={()=>{setUnit(v>=1000?1000:1);edit(String(v>=1000?v/1000:v))}}>{cap(v)}</button>)}</div>
     <div className="usage-custom">
       <input className="field" aria-label="Ngân sách tùy chỉnh" inputMode="decimal" disabled={busy} maxLength={10} autoComplete="off"
          value={input} onChange={e=>edit(e.target.value)} onFocus={e=>e.currentTarget.select()} onKeyDown={e=>{if(e.key==='Enter')apply()}}/>
       <div className="segments">{[1,1000].map(v=><button type="button" disabled={busy} key={v} aria-pressed={unit===v} onClick={()=>{if(valid)edit(String(mb/v).replace('.',','));setUnit(v)}}>{v===1?'MB':'GB'}</button>)}</div>
     </div>
     {!valid?<p className="usage-caution">Nhập từ 1 MB đến 100 GB, theo từng MB.</p>:next&&<p className="usage-caution">Mức này sẽ tạm dừng kết nối tính phí. Bạn vẫn dùng được USB và Wi-Fi không tính phí.</p>}
   </>}
   {!enabled&&u.limitMb>0&&<p className="usage-caution">Bỏ giới hạn sẽ cho phép tiếp tục kết nối. Quyền tải ảnh và video vẫn giữ nguyên.</p>}
   <details className="usage-help"><summary>Cách tính dung lượng</summary>
    <p>Ước tính dữ liệu Umi Link gửi và nhận trên 4G/5G, VPN và mạng tính phí, dùng chung cho mọi PC. Không tính cáp USB. Số liệu nhà mạng có thể khác.</p>
    <p>Cảnh báo ở 80%. Khi gần hết ngân sách, kết nối tính phí tạm dừng. Tự đặt lại vào ngày 1 hằng tháng theo giờ điện thoại.</p>
   </details>
   {error&&<p className="usage-caution" role="alert">{error}</p>}
   <Button className="full primary" disabled={!valid||busy||mb===u.limitMb} onClick={apply}>{busy?<LoaderCircle className="spin"/>:<Check/>}{enabled?'Lưu giới hạn':u.limitMb?'Bỏ giới hạn':'Chưa đặt giới hạn'}</Button>
 </div>
}
