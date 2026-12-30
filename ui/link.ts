import {useEffect,useRef} from 'react'
import {flushSync} from 'react-dom'

export interface Project {id:string;name:string;write:boolean;path?:string}
export interface Model {id:string;name:string;efforts:string[];effort:string;default:boolean;tiers?:string[];tier?:string}
export interface Question {id:string;text:string;secret:boolean;options:string[];descriptions?:string[];header?:string}
export interface Approval {thread:string;project:string;ticket:string;type:string;reason:string;detail:string;canAccept:boolean;questions:Question[];title?:string;source?:"desktop"|"link";created?:number;next?:boolean}
export interface State {turnModes?:boolean;desktopModes?:boolean;threadJobs?:boolean;desktopRuntime?:boolean;desktopActive?:string[];library?:boolean;libraryReady?:boolean;revision?:number;status:string;error:string;models:Model[];active:{thread:string;turn:string;project:string;started:number}[];projects:Project[];pending:Approval[]}
export interface Sample {n:number;avg:number;min:number;max:number;p50:number;p95:number;at:number;via:string}
export interface Peer {boundInternet?:boolean;terminal?:boolean;name:string;kid:string;ip:string;via:string;rtt:number|null;series:number[];testing:boolean;count:number;measured:Sample|null}
export type PowerAction='lock'|'sleep'|'restart'|'shutdown'
export interface Countdown {action:PowerAction;name:string;remain:number;seconds:number;mine?:boolean}
export type AccessKey='desktopChat'|'terminal'|'power'|'internet'|'audio'|'screenshot'|'screen'
export interface AccessView {revision:string;enabled:AccessKey[];held:AccessKey[];internetOn:boolean;waiting:AccessKey|'';expires:number}
export type DeskLayout='orbit'|'wave'|'led'|'type'|'clock'
export type DeskDesign={layout:DeskLayout;base:string;primary:string;secondary:string}
export interface MonitorOptions {design?:DeskDesign;scope:string;metrics:boolean;audio:boolean;music?:boolean;musicLocal?:boolean;screenshot?:boolean;screen?:boolean;screenLocal?:boolean}
export interface Controls {monitor?:MonitorOptions;access?:AccessView;terminal?:boolean;desktopChat?:boolean;power:boolean;registered:boolean;yogaBook?:boolean|null;remote:boolean;busy:boolean;pending?:Countdown}
export interface Tunnel {phase:string;problem:string;directory:string;domain:string;managedPort:number}
export interface Remote {internet:boolean;fixedHost:string;locate:boolean;tunnel:Tunnel}
export interface Trusted {audio?:boolean;screenshot?:boolean;screen?:boolean;held?:AccessKey[];terminal?:boolean;desktopChat?:boolean;provisioned?:boolean;kid:string;name:string;added:number;internet:boolean;power:boolean;registered:boolean}
export interface PC {
  accessRequest?:{ticket:string;key:AccessKey;name:string;via:string;expires:number}
  remote?:Remote;power?:Countdown
  cast:{state:string;name?:string;via?:string;control:boolean;width:number;height:number;message:string}
  mirror:Mirror;desktopQuestions:boolean;monitorDesign?:DeskDesign;shareMonitor?:boolean;shareNowPlaying?:boolean;shareQuota:boolean;library:boolean
  name:string;version:string;lan:boolean;usb:boolean;paused:boolean;minimize:boolean;folders:Project[];recent:string[]
  paired:Trusted[]
  network:{host:string;until:number;addresses:{ip:string;name:string}[];links:Peer[];lanError:string;usbError:string
    request?:{kid?:string;name:string;ticket:string;code:string;via:string;expires:number;confirmed?:boolean}}
  yogaBound?:boolean
  device:{status:string;name:string;installed:boolean;error:string}
  log:{text:string;at:number}[]
}
export interface Found {id:string;name:string;via:string;known:boolean;pair:boolean;ip:string}
export interface Invite {code:string;qr:string;remaining:number}
export interface HostPresence {state:'online'|'checking'|'nearby'|'metered'|'budget'|'unreachable';via:string}
export interface Phone {
  invite?:Invite;alias?:string
  name:string;ip:string;selected:string;host:string;status:string;via:string;mode:string
  hosts:Found[];saved:{id:string;name:string;alias?:string;mode?:string;used?:number;remote?:boolean;available?:boolean;presence?:HostPresence}[];stats:Peer|null
  remoteEnabled?:boolean;remoteAvailable?:boolean;remoteHint?:string
  error:string;code:string;confirmed:boolean;pcConfirmed:boolean;manual:boolean;fast:boolean;touchReady:boolean;voiceReady?:boolean
}
export interface Thread {id:string;title:string;updated:number;model:string;own:boolean;archived?:boolean;effort?:string}
export interface LibraryEntry extends Thread {project:string;group:string;section:string;sectionName:string;pinned:boolean;position:number}
export interface LibraryGroup {id:string;name:string;project:string;pinned:boolean}
export interface ThreadSection {id:string;name:string}
export interface MediaRef {key:string;name:string;kind:'image'|'video';mime:string;size:number;issue?:string}
export interface Part {media?:MediaRef[]|null;id:string;role:'user'|'assistant'|'tool';text:string;time:number;phase?:string;state?:string;label?:string;client?:string;photos?:number;source?:string;kind?:string;durationMs?:number|null;exitCode?:number|null}
export type Packet = {kind:string;[key:string]:any}
declare global {
  interface Window {
    chrome?:{webview?:{postMessage:(p:unknown)=>void;addEventListener:(type:string,fn:(e:MessageEvent)=>void)=>void}}
    UmiAndroid?:{send:(p:string)=>void}
  }
}
export const mobile=!!window.UmiAndroid
const listeners=new Set<(packet:Packet)=>void>()
let buffer=new Map<string, Packet>(),frame=0,selectedPc='',pcGeneration=0
function flush(){
  const items=Array.from(buffer.values());buffer.clear();frame=0
  for(const item of items)for(const fn of listeners)fn(item)
}
function receive(event:MessageEvent){
  const p=typeof event.data==='string'?JSON.parse(event.data):event.data
  if(!p||typeof p.kind!=='string')return
  if(mobile&&p.kind==='mobile'&&typeof p.selected==='string'&&p.selected!==selectedPc){
    cancelAnimationFrame(frame);buffer.clear();frame=0;selectedPc=p.selected;pcGeneration++
    // The bridge changes the destination immediately. Retire the previous
    // composer's handlers in this same event, even under heavy WebView load.
    const before=[...listeners]
    flushSync(()=>{for(const fn of before)fn(p)})
    return
  }
  if(p.kind==='delta'){
    const key=p.thread+':'+p.item
    const old=buffer.get(key)
    if(old)old.text+=p.text
    else buffer.set(key,p)
    if(!frame)frame=requestAnimationFrame(flush)
    return
  }
  if(buffer.size&&['part','done','history'].includes(p.kind)){cancelAnimationFrame(frame);flush()}
  for(const fn of listeners)fn(p)
}
if(mobile)window.addEventListener('message',receive)
else window.chrome?.webview?.addEventListener('message',receive)
export function usePackets(fn:(p:Packet)=>void){
  const latest=useRef(fn);latest.current=fn
  useEffect(()=>{const cb=(p:Packet)=>latest.current(p);listeners.add(cb);return()=>{listeners.delete(cb)}},[])
}
export function uid(){return crypto.randomUUID()}
export function send(op:string,data:Record<string,unknown>={}){
  const packet={op,...data,...(mobile&&/^[A-F0-9]{24}$/.test(selectedPc)?{_pc:selectedPc}:{})}
  if(mobile)window.UmiAndroid?.send(JSON.stringify(packet))
  else window.chrome?.webview?.postMessage(packet)
}
// A delayed read, timer or callback from a retired chat must not inherit
// another PC's address, including after switching away and back.
export function senderForPc(host?:string):typeof send{
  if(!mobile)return send
  const generation=pcGeneration
  return (op,data)=>{if(generation===pcGeneration&&host===selectedPc)send(op,data)}
}
export const copy=(text:string)=>send('copy',{text})
export const transport=(via:string)=>via==='usb'?'USB':via==='remote'?'Internet':'Wi-Fi'
export function ms(n:number|null|undefined){return n==null?'—':n.toLocaleString('vi-VN',{maximumFractionDigits:n<10?2:1})}
export function clock(at:number){return new Date(at).toLocaleTimeString('vi-VN',{hour:'2-digit',minute:'2-digit'})}
export function date(at:number){return new Date(at).toLocaleDateString('vi-VN',{day:'2-digit',month:'2-digit',year:'numeric'})}
export function ago(at:number){const s=(Date.now()-at)/1000
  return s<60?'Vừa xong':s<3600?Math.floor(s/60)+' phút':s<86400?clock(at):new Date(at).toLocaleDateString('vi-VN',{day:'2-digit',month:'2-digit'})}
export const splitCode=(code:string)=>code.substring(0,4)+'  '+code.substring(4)
export const empty:State={status:'starting',error:'',models:[],active:[],projects:[],pending:[]}
export const modelName=(name:string)=>name.replace(/^gpt-/i,'GPT-').replace(/-(\D\w*)$/,(_m,s)=>' '+s[0].toUpperCase()+s.slice(1))
export const efforts:Record<string,string>={low:'Thấp',medium:'Vừa',high:'Cao',xhigh:'Rất cao',max:'Tối đa',ultra:'Ultra',persistent:'Liên tục'}
export type Page='home'|'chats'|'projects'|'devices'|'settings'|'mirror'|'monitor'|'screen'
export interface Alerts {jobs?:boolean;enabled:boolean;granted:boolean;running:boolean;background?:boolean}
export interface Mirror {installed:boolean;state:string;version:string;problem:string;via:string;readOnly:boolean;quality:string;wifi:string}
export interface Quota {available:boolean;fiveReset?:number;weekReset?:number;source:string;members:number;loaded:number;five:number|null;week:number|null;speed:number|null;speedAt:number;updated:number;message:string;accounts:{position:number;five:number|null;week:number|null;at:number;fiveReset?:number;weekReset?:number}[]}
