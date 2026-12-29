import {useEffect,useRef,useState} from 'react'
import {Activity,ChartNoAxesColumn,Check,Clock3,Gauge,MonitorDot,RotateCcw,Smartphone,Type} from 'lucide-react'
import {Button,Sheet} from './Shared'
import {send,usePackets,type DeskDesign,type DeskLayout} from './link'
import {defaultDesign,deskColors,faces,hex,palettes,rgb,safeDesign,validHex} from './deskTheme'
import {MonitorPreview} from './Monitor'
import './monitor-designer.css'

const icons={orbit:Gauge,wave:Activity,led:ChartNoAxesColumn,type:Type,clock:Clock3}
const slots={base:'Nền',primary:'CPU · 5 giờ',secondary:'RAM · Tuần'}
type Slot=keyof typeof slots
const equal=(a:DeskDesign,b:DeskDesign)=>a.layout===b.layout&&a.base===b.base&&a.primary===b.primary&&a.secondary===b.secondary
function Preview({design,portrait}:{design:DeskDesign;portrait:boolean}){
 const ref=useRef<HTMLDivElement>(null)
 useEffect(()=>{
  const element=ref.current
  if(!element)return
  const fit=()=>{
   const scale=Math.min(element.clientWidth/(portrait?384:790),element.clientHeight/(portrait?794:366))
   element.style.setProperty('--screen-scale',String(scale))
  }
  fit();const observer=new ResizeObserver(fit);observer.observe(element)
  return()=>observer.disconnect()
 },[portrait])
 return <div ref={ref} className={'desk-model'+(portrait?' upright':'')}>
  <MonitorPreview design={design} portrait={portrait}/>
 </div>
}
function ColorTuner({value,update,setValid}:{value:string;update:(v:string)=>void;setValid:(v:boolean)=>void}){
 const [input,edit]=useState(value)
 const color=rgb(value)
 function text(v:string){
   const next=(v.startsWith('#')?v:'#'+v).toUpperCase()
   edit(next);setValid(validHex(next));if(validHex(next))update(next)
 }
 function channel(n:number,i:number){
   const values=color.slice();values[i]=n;text(hex(values))
 }
 return <div className="color-tuner">
  <label className="hex-entry"><span style={{background:value}}/><input aria-label="Mã màu HEX" value={input} maxLength={7} spellCheck={false}
   aria-invalid={!validHex(input)} onChange={e=>text(e.currentTarget.value)} onFocus={e=>e.currentTarget.select()}/></label>
  <div className="rgb-sliders">{['Đỏ','Lục','Lam'].map((name,i)=>{
   const start=color.slice(),end=color.slice();start[i]=0;end[i]=255
   return <label key={name}><span>{name}</span>
    <input type="range" aria-label={name} min={0} max={255} value={color[i]} onChange={e=>channel(e.currentTarget.valueAsNumber,i)}
     style={{backgroundImage:'linear-gradient(to right,'+hex(start)+','+hex(end)+')'}}/><b>{color[i]}</b></label>
  })}</div>
 </div>
}

export function MonitorDesigner({design:initial,close}:{design?:DeskDesign;close:()=>void}){
 const saved=safeDesign(initial)
 const [design,select]=useState(saved)
 const [slot,pick]=useState<Slot>('primary')
 const [portrait,turn]=useState(false)
 const [valid,setValid]=useState(true)
 const [revision,bump]=useState(0)
 const [waiting,wait]=useState(false)
 const [error,warn]=useState('')
 const colors=deskColors(design)
 const changed=!equal(saved,design)
 function replace(next:DeskDesign){select(next);bump(n=>n+1);setValid(true);warn('')}
 const apply=()=>{if(valid&&changed&&!waiting){wait(true);warn('');send('monitorDesign',{design})}}
 usePackets(p=>{
  if(!waiting)return
  if(p.kind==='local'&&p.monitorDesign&&equal(p.monitorDesign,design))close()
  else if(p.kind==='error'&&p.op==='monitorDesign'){wait(false);warn('Không lưu được giao diện. Hãy thử lại.')}
 })
 useEffect(()=>{
  if(!waiting)return
  const id=window.setTimeout(()=>{wait(false);warn('Chưa xác nhận được thay đổi. Hãy thử lại.')},7000)
  return()=>window.clearTimeout(id)
 },[waiting])
 return <Sheet title="Giao diện Theo dõi" wide icon={<MonitorDot/>} close={close}>
  <div className="designer">
   <div className="design-stage">
    <div className="design-stage-top"><b>Xem trước</b><div className="preview-directions">
     <button type="button" aria-pressed={!portrait} onClick={()=>turn(false)}><Smartphone/>Ngang</button>
     <button type="button" aria-pressed={portrait} onClick={()=>turn(true)}><Smartphone/>Dọc</button>
    </div></div>
    <Preview design={design} portrait={portrait}/>
    <span>Dữ liệu mẫu · Áp dụng cho điện thoại kết nối với PC này</span>
   </div>
   <div className="design-options" inert={waiting}>
    <div>
     <b>Phong cách</b>
     <div className="design-faces">{(Object.keys(faces) as DeskLayout[]).map(layout=>{
       const Icon=icons[layout]
       return <button type="button" key={layout} aria-pressed={design.layout===layout} onClick={()=>select({...design,layout})}>
        <Icon/>{faces[layout]}</button>
     })}</div>
    </div>
    <div><b>Bảng màu</b>
     <div className="design-palettes">{palettes.map(([label,base,primary,secondary])=>
      <button type="button" key={label} title={label} aria-label={label} aria-pressed={design.base===base&&design.primary===primary&&design.secondary===secondary} onClick={()=>replace({...design,base,primary,secondary})}>
       <i style={{background:base}}><span style={{background:primary}}/><span style={{background:secondary}}/></i>
      </button>)}</div>
    </div>
    <div><b>Tùy chỉnh màu</b>
     <div className="design-channels">{(Object.keys(slots) as Slot[]).map(key=><button type="button" key={key} aria-pressed={slot===key} onClick={()=>{pick(key);replace(design)}}>
      <i style={{background:design[key]}}/>{slots[key]}</button>)}</div>
     <ColorTuner key={slot+revision} value={design[slot]} update={color=>select({...design,[slot]:color})} setValid={setValid}/>
    </div>
    <div role="status" className={'design-note'+(!valid||error?' red':'')}>{error||(!valid?'Nhập đủ 6 ký tự, ví dụ #57E2C6.':colors.adjusted?'Đã tăng tương phản khi hiển thị để số dễ đọc.':'Màu dùng chung cho đồng hồ, biểu đồ và thanh hạn mức.')}</div>
   </div>
  </div>
  <div className="design-submit">
   <Button className="thin" disabled={waiting} onClick={()=>replace(defaultDesign)}><RotateCcw/>Mặc định</Button>
   <Button className="primary" disabled={waiting||!valid||!changed} onClick={apply}><Check/>{waiting?'Đang lưu…':'Áp dụng'}</Button>
  </div>
 </Sheet>
}
