import {memo,useEffect,useRef,useState,type CSSProperties,type RefObject} from 'react'
import {LoaderCircle,RotateCcw,Check,ChevronDown,ChevronRight,Infinity as Continuous,SlidersHorizontal,Zap} from 'lucide-react'
import {efforts,mobile,modelName,type Model,type Thread} from './link'
import {Sheet} from './Shared'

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
// Animate three short, repeating strips, not individual dots. Only the
// compositor moves while the sheet is visible. No animation clock in JS.
const EnergyDust=memo(function EnergyDust(){
 const [visible,show]=useState(!document.hidden)
 useEffect(()=>{
  const visibility=()=>show(!document.hidden)
  document.addEventListener('visibilitychange',visibility)
  return()=>document.removeEventListener('visibilitychange',visibility)
 },[])
 return <span className={'energy-dust'+(visible?'':' paused')}>
  {[13,11,8].map((count,layer)=>{
    const dots=Array.from({length:count},(_,i)=>
      <i key={i} style={{left:((i+.2+((i*1.618+layer*.341)%1)*.6)*100/count)+'%',
        top:15+(i*39.173+layer*17.9+i*i*4.387)%66+'%',opacity:.44+((i*7+layer*17)%53)/100}}/>)
    return <span className="dust-stream" key={layer}><span>{dots}</span><span>{dots}</span></span>
  })}
 </span>
})
function Energy({value:{selected,effort,tier,available,select},desktop,flush,chooseModel}:{value:Options;desktop?:DesktopChoice;flush:RefObject<(()=>boolean)|null>;chooseModel:()=>void}){
 const levels=[...new Set(selected?.efforts||[])].sort((a,b)=>order.indexOf(a)-order.indexOf(b))
 const [level,change]=useState(effort),[speed,boost]=useState(tier)
 const last=useRef(effort==='persistent'?(levels.filter(e=>e!=='persistent').at(-1)||''):effort)
 const position=Math.max(0,levels.indexOf(level)),persistent=level==='persistent'
 const enabled=!!selected&&levels.length>0&&!desktop?.busy
 const fast=available.includes('priority')?'priority':available[0]
 const timer=useRef(0),dirty=useRef(false),touching=useRef(false)
 const latest=useRef({level:effort,speed:tier})
 const busy=useRef(false)
 useEffect(()=>{
   if(busy.current&&!desktop?.busy&&!dirty.current){
     latest.current={level:effort,speed:tier}
     change(effort);boost(tier)
   }
   busy.current=!!desktop?.busy
 },[desktop?.busy,effort,tier])
 useEffect(()=>()=>{clearTimeout(timer.current);flush.current=null},[flush])
 flush.current=()=>{
   clearTimeout(timer.current)
   if(!dirty.current||!enabled)return false
   dirty.current=false
   const next=latest.current
   if(next.level===effort&&next.speed===tier)return false
   if(desktop){desktop.apply(next.level,next.speed);return true}
   select(selected.id,next.level,next.speed);return false
 }
 function defer(){
   clearTimeout(timer.current)
   if(!touching.current&&dirty.current)timer.current=window.setTimeout(()=>flush.current?.(),desktop?400:150)
 }
 function touch(){touching.current=true;clearTimeout(timer.current)}
 function release(){touching.current=false;defer()}
 function updateSpeed(next:string){
   if(!enabled)return
   latest.current.speed=next;dirty.current=true;boost(next);defer()
 }
 function adjust(next:string){
   if(!enabled||!levels.includes(next))return
   if(next!=='persistent')last.current=next
   latest.current.level=next;dirty.current=true;change(next);defer()
 }
 const label=(e:string)=>efforts[e]||e
 const continuous=levels.includes('persistent')
 const steps=Math.max(1,levels.length-1)
 const title=level==='persistent'?'Persistent':label(level)
 const move=useRef<{x:number;drag:boolean}|null>(null)
 const limit=level==='ultra'||speed!==normal
 return <div className={'energy-picker'+(persistent?' is-persistent':level==='ultra'?' is-ultra':'')+(speed!==normal?' is-fast':'')}>
   <div className="energy-current">
    {fast?<button className="boost" type="button" aria-label={speedNames[speed===normal?fast:speed]} title={speedNames[speed===normal?fast:speed]}
       aria-pressed={speed!==normal} disabled={!enabled} onClick={()=>updateSpeed(speed===normal?fast:normal)}><Zap/></button>:<span/>}
    <button className="energy-model" type="button" disabled={!selected} aria-label={'Đổi mô hình · '+(selected?modelName(selected.id):'Codex')} onClick={()=>{flush.current?.();chooseModel()}}>
      <strong aria-live="polite">{title}</strong>
      <span>{selected?modelName(selected.id).replace(/^GPT[- ]/i,''):'Codex'}<ChevronRight/></span>
    </button>
    <button className="energy-default" type="button" aria-label="Đặt lại mức mặc định" disabled={!enabled} onClick={()=>{adjust(selected.effort);updateSpeed(selected.tier&&available.includes(selected.tier)?selected.tier:normal)}}>{desktop?.busy?<LoaderCircle className="spin"/>:<RotateCcw/>}</button>
   </div>
   {limit&&<p className="energy-hint">{level==='ultra'?'Tiêu hao hạn mức nhanh hơn':speedNames[speed]+' có thể dùng thêm hạn mức.'}</p>}
   {levels.length>1&&<div className="energy-rail" onPointerDown={touch} onPointerCancel={release} onPointerUp={release} onLostPointerCapture={release}
    style={{'--amount':position/steps,'--gap':continuous&&!persistent?1/steps:0} as CSSProperties}>
    <div className="energy-track" aria-hidden="true"/>
    <div className="energy-fill" aria-hidden="true"><EnergyDust/></div>
    <input type="range" aria-label="Mức suy luận" aria-valuetext={label(level)} min={0} max={steps} step={1} value={position} disabled={!enabled}
       onChange={e=>adjust(levels[Number(e.currentTarget.value)])}/>
    {continuous&&<button type="button" className="continuous" aria-label="Liên tục" title="Liên tục" aria-pressed={persistent} disabled={!enabled}
       onPointerDown={e=>{move.current={x:e.clientX,drag:false};e.currentTarget.setPointerCapture(e.pointerId)}}
       onPointerMove={e=>{
         const drag=move.current
         if(!drag||!e.currentTarget.hasPointerCapture(e.pointerId)||!drag.drag&&Math.abs(drag.x-e.clientX)<6)return
         drag.drag=true
         const rect=e.currentTarget.parentElement!.getBoundingClientRect()
         adjust(levels[Math.max(0,Math.min(steps,Math.round((e.clientX-rect.left-17)*steps/Math.max(1,rect.width-34))))])
       }}
       onPointerCancel={()=>{move.current=null}}
       onClick={e=>{
         const drag=move.current?.drag;move.current=null
         if(drag&&e.detail!==0)return
         adjust(persistent?last.current:'persistent')
       }}><span><Continuous/></span></button>}
   </div>}
   {desktop?.error&&<p className="energy-error" role="alert">{desktop.error}</p>}
 </div>
}
export function TurnSheet({type,close,models,value,desktop,chooseModel}:{type:string;close:()=>void;chooseModel:()=>void;models:Model[];value:Options;desktop?:DesktopChoice}){
 const {selected,effort,tier,available,select}=value
 const speed=type==='speed',model=type==='model'
 const flush=useRef<(()=>boolean)|null>(null)
 function dismiss(){
   if(!speed&&!model)flush.current?.()
   close()
 }
 function pick(m:Model){
    if(!desktop){select(m.id);close();return}
    const level=m.efforts.includes(effort)?effort:m.effort
    const nextTier=tier===normal||m.tiers?.includes(tier)?tier:normal
    desktop.apply(level,nextTier,m.id)
 }
 return <Sheet compact={!model&&!speed} title={model?'Mô hình Codex':speed?'Tốc độ Codex':'Mức suy luận'} close={dismiss} icon={speed?<Zap/>:<SlidersHorizontal/>}>
   {!model&&!speed?<Energy key={selected?.id} value={value} desktop={desktop} flush={flush} chooseModel={chooseModel}/>:<>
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
