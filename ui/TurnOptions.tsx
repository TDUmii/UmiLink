import {useRef,useState} from 'react'
import {BrainCircuit,Check,ChevronDown,Infinity as Continuous,SlidersHorizontal,Zap} from 'lucide-react'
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
 return {selected,available,effort,tier,select,open,applied}
}
type Options=ReturnType<typeof useTurnOptions>
interface Controls {value:Options;disabled:boolean;modal:(id:string)=>void}
export function TurnControls({value:{selected,effort,tier,available},disabled,modal}:Controls){
 const fast=tier!==normal
 const name=speedNames[tier]||'Tiêu chuẩn'
 return <>
  {!mobile&&<button className="model-selector" aria-label="Chọn mô hình Codex" disabled={!selected||disabled} onClick={()=>modal('model')}><span>{selected?modelName(selected.id):'Mô hình'}</span><ChevronDown/></button>}
  {effort&&<button className={'effort-selector'+(effort==='persistent'?' persistent':'')} aria-label={'Mức suy luận · '+(efforts[effort]||effort)} disabled={disabled} onClick={()=>modal('effort')}>
   {effort==='persistent'?<Continuous/>:<BrainCircuit/>}<span>{efforts[effort]||effort}</span><ChevronDown/></button>}
  {available.length>0&&<button className={'speed-choice'+(fast?' enabled':'')} aria-label={'Tốc độ Codex · '+name} title={'Tốc độ Codex · '+name} disabled={disabled} onClick={()=>modal('speed')}>
    <Zap/><span>{fast?name:'Fast'}</span>{!fast&&<i/>}
  </button>}
 </>
}
export function TurnSheet({type,close,models,value:{selected,effort,tier,available,select}}:{type:string;close:()=>void;models:Model[];value:Options}){
 const speed=type==='speed',model=type==='model'
 return <Sheet title={model?'Mô hình Codex':speed?'Tốc độ Codex':'Mức suy luận'} close={close} icon={speed?<Zap/>:model?<SlidersHorizontal/>:<BrainCircuit/>}>
   {speed&&<div className="option-subtitle">{selected?modelName(selected.id):'Codex'} · Áp dụng từ lượt gửi tiếp theo</div>}
   <div className={'option-list mode-options '+type}>{model?models.map(m=>
     <button className={'pick-row '+(m.id===selected?.id?'picked':'')} key={m.id} aria-pressed={m.id===selected?.id} onClick={()=>{select(m.id);close()}}>
      <span className="mode-copy"><b>{modelName(m.id)}</b>{(m.efforts.includes('persistent')||!!m.tiers?.length)&&<small>{[m.efforts.includes('persistent')?'Liên tục':'',...(m.tiers||[]).map(v=>speedNames[v])].filter(Boolean).join(' · ')}</small>}</span>
      {m.default&&<span className="tag">Trên PC</span>}{m.id===selected?.id&&<Check/>}</button>):
    speed?[normal,...available].map(v=>
     <button key={v} className={'pick-row speed-row '+(v===tier?'picked':'')} aria-pressed={v===tier} onClick={()=>{select(selected.id,effort,v);close()}}>
      {v!==normal?<Zap/>:<SlidersHorizontal/>}<span className="mode-copy"><b>{speedNames[v]}</b><small>{descriptions[v]}</small></span>{v===tier&&<Check/>}</button>):
    selected?.efforts.map(v=>
     <button key={v} className={'pick-row '+(v===effort?'picked':'')} aria-pressed={v===effort} onClick={()=>{select(selected.id,v,tier);close()}}>
      <span className="mode-copy"><b>{efforts[v]||v}</b>{v==='persistent'&&<small>Tiếp tục làm việc với tác vụ dài cho đến khi xong hoặc bạn dừng.</small>}</span>
      {v==='persistent'&&<Continuous className="infinity-mark"/>}{v===effort&&<Check/>}</button>)}</div>
   {speed&&<p className="mode-fine">Tốc độ phản hồi của mô hình do dịch vụ Codex quyết định. Cài đặt này không đổi đường truyền USB hoặc Wi-Fi.</p>}
 </Sheet>
}
