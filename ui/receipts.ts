import {useEffect,useRef} from 'react'
import {senderForPc,uid} from './link'

type Lookup={client:string;operation:'send'|'steer'|'decision';thread:string;project:string;ticket?:string}
type Probe={request:Lookup;timer:number;tries:number;until:number}

// Only inspect the receipt. The original operation and its payload are never retried.
// No interval runs when there are no outstanding messages.
export function useReceiptChecks(host:string|undefined,connection:string|undefined,online:boolean,supported:boolean){
 const open=useRef(new Map<string,Probe>())
 const active=useRef(false)
 const send=senderForPc(host)
 function finish(client:string){
   clearTimeout(open.current.get(client)?.timer)
   open.current.delete(client)
 }
 function clear(){for(const id of open.current.keys())finish(id)}
 function schedule(probe:Probe,delay:number){
   clearTimeout(probe.timer)
   if(!active.current)return
   probe.timer=window.setTimeout(()=>{
     const {request}=probe
     if(open.current.get(request.client)!==probe||!active.current)return
     if(Date.now()>=probe.until){finish(request.client);return}
     send('deliveryStatus',{...request,rid:uid()})
     if(open.current.get(request.client)===probe&&++probe.tries<7)schedule(probe,Math.min(20000,2000*probe.tries))
   },delay)
 }
 function begin(request:Lookup){
   if(!supported)return
   finish(request.client)
   if(open.current.size>=32)finish(open.current.keys().next().value!)
   const probe={request,timer:0,tries:0,until:Date.now()+600000}
   open.current.set(request.client,probe)
   schedule(probe,4000)
 }
 useEffect(()=>{
   active.current=online&&supported
   const check=()=>{
     if(document.visibilityState!=='visible')return
     for(const probe of open.current.values()){
       probe.tries=0
       schedule(probe,100)
     }
   }
   if(active.current)check()
   document.addEventListener('visibilitychange',check)
   return()=>{
     active.current=false
     document.removeEventListener('visibilitychange',check)
     for(const probe of open.current.values())clearTimeout(probe.timer)
   }
 },[host,connection,online,supported])
 useEffect(()=>clear,[host])
 return {begin,finish,clear}
}
