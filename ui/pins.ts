import {useMemo,useRef,useState} from 'react'
import {usePackets} from './link'

// Store only opaque thread IDs in this installation. Pins must never promote a
// thread the PC no longer publishes or modify the Codex Desktop workspace.
const maxPins=100
const valid=(id:unknown):id is string=>typeof id==='string'&&/^[A-Za-z0-9][A-Za-z0-9._-]{0,127}$/.test(id)
export const pinKey=(host:string)=>'umi:thread-pins:1:'+host
function load(host:string):string[]{
 if(!valid(host))return []
 try{
   const raw=localStorage.getItem(pinKey(host))
   if(!raw||raw.length>14000)return []
   const ids:unknown=JSON.parse(raw)
   return Array.isArray(ids)?[...new Set(ids.filter(valid))].slice(0,maxPins):[]
 }catch{return []}
}
export function useThreadPins(host:string){
 const [saved,setSaved]=useState(()=>load(host))
 const current=useRef(saved)
 const ranks=useMemo(()=>new Map(saved.map((id,i)=>[id,i])),[saved])
 const has=(id:string)=>ranks.has(id)
 const compare=(a:{id:string},b:{id:string})=>(ranks.get(a.id)??maxPins)-(ranks.get(b.id)??maxPins)
 function change(ids:string[],add:boolean){
   if(!valid(host)||!ids.length||!ids.every(valid))return 'Chưa thể lưu ghim cho hội thoại này.'
   const targets=new Set(ids)
   const list=current.current.filter(id=>!targets.has(id))
   if(add)list.unshift(...targets)
   if(list.length>maxPins)return 'Mỗi PC lưu tối đa '+maxPins+' ghim. Hãy bỏ bớt ghim cũ.'
   try{
     if(list.length)localStorage.setItem(pinKey(host),JSON.stringify(list))
     else localStorage.removeItem(pinKey(host))
   }catch{return 'Điện thoại chưa lưu được ghim. Kiểm tra bộ nhớ trống.'}
   current.current=list;setSaved(list)
   return ''
 }
 usePackets(p=>{
   if(p.kind==='threadChanged'&&(p.action==='archive'||p.action==='delete')&&current.current.includes(p.thread))change([p.thread],false)
 })
 return {has,compare,change,enabled:valid(host)}
}
