import {useRef,useState} from 'react'
import {LoaderCircle,RotateCcw,Check,ChevronDown,Infinity as Continuous,SlidersHorizontal,Zap} from 'lucide-react'
import {efforts,mobile,modelName,type Model,type Thread} from './link'
import {Button,Sheet} from './Shared'

type Choice={model:string;effort:string;tier:string}
const normal='default'
const speedNames:Record<string,string>={default:'Tiêu chuẩn',priority:'Fast',ultrafast:'Ultrafast'}
const descriptions:Record<string,string>={default:'Mức sử dụng thông thường.',priority:'Ưu tiên phản hồi nhanh. Có thể dùng thêm hạn mức.',ultrafast:'Tốc độ cao nhất của mô hình. Có thể dùng thêm hạn mức.'}
function read(key:string):Partial<Choice>{
 try{const obj=JSON.parse(localStorage.getItem(key)||'{}');return obj&&typeof obj==='object'?obj:{}}catch{return {}}
}
function resolve(models:Model[],prefs:Partial<Choice>){
 const selected=models.find(m=>m.id===prefs.model)||models.find(m=>m.default)||models[0]
 const effort=prefs.effort&&selected?.efforts.includes(prefs.effort)?prefs.effort:selected?.effort||''
 const available:string[]=(selected?.tiers||[]).filter(t=>t==='priority'||t==='ultrafast')
 const tier=prefs.tier===normal||available.includes(prefs.tier||'')?prefs.tier!:available.includes(selected?.tier||'')?selected.tier!:normal
 return {selected,available,effort,tier}
}
export function useTurnOptions(models:Model[],host:string){
 const key='codex-mode:1:'+host
 const [prefs,update]=useState<Partial<Choice>>(()=>read(key))
 const dirty=useRef(false)
 const {selected,available,effort,tier}=resolve(models,prefs)
 function select(modelId:string,nextEffort?:string,nextTier?:string){
  const model=models.find(m=>m.id===modelId)
  if(!model)return
  const prev=read(key+':'+model.id)
  const next=resolve(models,{model:model.id,effort:nextEffort||prev.effort,tier:nextTier||prev.tier})
  const value={model:model.id,effort:next.effort,tier:next.tier}
  dirty.current=true;update(value)
  localStorage.setItem(key,JSON.stringify(value))
  localStorage.setItem(key+':'+model.id,JSON.stringify(value))
 }
 function open(row:Thread){
  dirty.current=false
  if(!row.id){update(read(key));return}
  const target=models.find(m=>m.id===row.model)
  const remembered=target?read(key+':'+target.id):read(key)
  update({...remembered,model:target?.id||remembered.model,effort:row.effort||remembered.effort})
 }
 function applied(row:{model?:string;effort?:string;serviceTier?:string;[key:string]:unknown}){
  if(!row.model||dirty.current||!models.some(m=>m.id===row.model))return
  update({model:row.model,effort:row.effort,tier:row.serviceTier})
 }
 function synced(choice:Choice){dirty.current=true;update(choice)}
 return {selected,available,effort,tier,select,open,applied,synced}
}
type Options=ReturnType<typeof useTurnOptions>
export interface DesktopChoice {apply:(effort:string,tier:string,model?:string)=>void;busy:boolean;error:string;basic:boolean}
interface Controls {value:Options;disabled:boolean;modal:(id:string)=>void}
export function TurnControls({value:{selected,effort,tier,available},disabled,modal}:Controls){
 const fast=tier!==normal
 const name=speedNames[tier]||'Tiêu chuẩn'
 return <>
  {!mobile&&<button className="model-selector" aria-label="Chọn mô hình Codex" disabled={!selected||disabled} onClick={()=>modal('model')}><span>{selected?modelName(selected.id):'Mô hình'}</span><ChevronDown/></button>}
  {effort&&<button className={'effort-selector'+(effort==='persistent'?' persistent':'')} aria-label={'Mức suy luận · '+(efforts[effort]||effort)} disabled={disabled} onClick={()=>modal('effort')}>
   {effort==='persistent'?<Continuous/>:<SlidersHorizontal/>}<span>{efforts[effort]||effort}</span><ChevronDown/></button>}
  {available.length>0&&<button className={'speed-choice'+(fast?' enabled':'')} aria-label={'Tốc độ Codex · '+name} title={'Tốc độ Codex · '+name} disabled={disabled} onClick={()=>modal('speed')}>
    <Zap/><span>{fast?name:'Fast'}</span>{!fast&&<i/>}
  </button>}
 </>
}
const order=['none','minimal','low','medium','high','xhigh','max','ultra','persistent']
function Energy({value:{selected,effort,tier,available,select},desktop,close}:{value:Options;desktop?:DesktopChoice;close:()=>void}){
 const levels=[...new Set(selected?.efforts||[])].sort((a,b)=>order.indexOf(a)-order.indexOf(b))
 const [level,change]=useState(effort),[speed,boost]=useState(tier)
 const last=useRef(effort==='persistent'?(levels.filter(e=>e!=='persistent').at(-1)||''):effort)
 const position=Math.max(0,levels.indexOf(level)),persistent=level==='persistent'
 const enabled=!!selected&&levels.length>0&&!desktop?.busy
 const fast=available.includes('priority')?'priority':available[0]
 function adjust(next:string){
   if(!enabled||!levels.includes(next))return
   if(next!=='persistent')last.current=next
   change(next)
 }
 function done(){
   if(!enabled)return
   if(desktop){desktop.apply(level,speed);return}
   select(selected.id,level,speed);close()
 }
 const label=(e:string)=>efforts[e]||e
 const amount=100*position/Math.max(1,levels.length-1)
 return <div className="energy-picker">
   <div className="energy-current">
    <span><small>{selected?modelName(selected.id):'Codex'}{desktop?(desktop.basic?' · Lượt này':' · PC'):''}</small>
    <strong aria-live="polite">{label(level)}</strong></span>
    <button type="button" aria-label="Đặt lại mức mặc định" disabled={!enabled} onClick={()=>{adjust(selected.effort);boost(selected.tier&&available.includes(selected.tier)?selected.tier:normal)}}><RotateCcw/></button>
   </div>
   {levels.length>1&&<div className="energy-rail">
    <div className="energy-track" aria-hidden="true"><i style={{width:amount+'%'}}/>{levels.map((v,n)=><b key={v} className={n<=position?'on':''}/>)}</div>
    <input type="range" aria-label="Mức suy luận" aria-valuetext={label(level)} min={0} max={levels.length-1} step={1} value={position} disabled={!enabled}
       onChange={e=>adjust(levels[Number(e.currentTarget.value)])}/>
    <div className="energy-ends" aria-hidden="true"><span>{label(levels[0])}</span><span>{label(levels.at(-1)!)}</span></div>
   </div>}
   <div className="energy-options">
     {fast&&<button type="button" className="boost" disabled={!enabled} aria-pressed={speed!==normal} onClick={()=>boost(speed===normal?fast:normal)}><Zap/>{speed===normal?speedNames[fast]:speedNames[speed]}{speed!==normal&&<Check/>}</button>}
     {levels.includes('persistent')&&<button type="button" className="continuous" aria-pressed={persistent} disabled={!enabled||levels.length===1} onClick={()=>adjust(persistent?last.current:'persistent')}><Continuous/>Liên tục{persistent&&<Check/>}</button>}
   </div>
   {speed!==normal&&<p className="energy-hint">{speedNames[speed]} có thể dùng thêm hạn mức.</p>}
   {desktop?.error&&<p className="energy-error" role="alert">{desktop.error}</p>}
   <Button className="primary full" disabled={!enabled} onClick={done}>{desktop?.busy?<><LoaderCircle className="spin"/>Đang đồng bộ…</>:desktop?desktop.basic?'Áp dụng cho lượt này':'Áp dụng trên PC':'Xong'}</Button>
 </div>
}
export function TurnSheet({type,close,models,value,desktop}:{type:string;close:()=>void;models:Model[];value:Options;desktop?:DesktopChoice}){
 const {selected,effort,tier,available,select}=value
 const speed=type==='speed',model=type==='model'
 function pick(m:Model){
    if(!desktop){select(m.id);close();return}
    const level=m.efforts.includes(effort)?effort:m.effort
    const nextTier=tier===normal||m.tiers?.includes(tier)?tier:normal
    desktop.apply(level,nextTier,m.id)
 }
 return <Sheet title={model?'Mô hình Codex':speed?'Tốc độ Codex':'Mức suy luận'} close={close} icon={speed?<Zap/>:<SlidersHorizontal/>}>
   {!model&&!speed?<Energy key={selected?.id} value={value} desktop={desktop} close={close}/>:<>
   {speed&&<div className="option-subtitle">{selected?modelName(selected.id):'Codex'}{desktop?' · PC':''}</div>}
   <div className={'option-list mode-options '+type}>{model?models.map(m=>
     <button className={'pick-row '+(m.id===selected?.id?'picked':'')} key={m.id} aria-pressed={m.id===selected?.id} disabled={!!desktop?.busy} onClick={()=>pick(m)}>
      <span className="mode-copy"><b>{modelName(m.id)}</b>{(m.efforts.includes('persistent')||!!m.tiers?.length)&&<small>{[m.efforts.includes('persistent')?'Liên tục':'',...(m.tiers||[]).map(v=>speedNames[v])].filter(Boolean).join(' · ')}</small>}</span>
      {m.default&&<span className="tag">Mặc định</span>}{m.id===selected?.id&&<Check/>}</button>):
    [normal,...available].map(v=>
     <button key={v} className={'pick-row speed-row '+(v===tier?'picked':'')} disabled={desktop?.busy} aria-pressed={v===tier} onClick={()=>{if(desktop){desktop.apply(effort,v);return}select(selected.id,effort,v);close()}}>
      {v!==normal?<Zap/>:<SlidersHorizontal/>}<span className="mode-copy"><b>{speedNames[v]}</b><small>{descriptions[v]}</small></span>{v===tier&&<Check/>}</button>)}</div>
   {desktop?.busy&&<p className="mode-fine">Đang đồng bộ với PC…</p>}
   {desktop?.error&&<p className="energy-error" role="alert">{desktop.error}</p>}
   </>}
 </Sheet>
}
