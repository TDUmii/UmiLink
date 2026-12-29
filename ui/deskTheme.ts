import type {CSSProperties} from 'react'
import type {DeskDesign,DeskLayout} from './link'

export const faces:Record<DeskLayout,string>={orbit:'Quỹ đạo',wave:'Sóng',led:'LED',type:'Tối giản',clock:'Đồng hồ'}
export const palettes=[
 ['Cực quang','#0D111A','#57E2C6','#B69FFF'],
 ['Biển đêm','#061D29','#41CFFF','#75EFC8'],
 ['Hoàng hôn','#26131F','#FFAE82','#FC88B7'],
 ['Hổ phách','#171509','#FFD46B','#DAFF89'],
 ['Sương sớm','#F1F6FC','#087665','#6944C0'],
 ['Mực đen','#060709','#F5F7F9','#A5B9C9']
] as const
export const defaultDesign:DeskDesign={layout:'orbit',base:palettes[0][1],primary:palettes[0][2],secondary:palettes[0][3]}
export const validHex=(c:unknown):c is string=>typeof c==='string'&&/^#[a-fA-F0-9]{6}$/.test(c)
export function safeDesign(d?:DeskDesign):DeskDesign{
 return d&&Object.hasOwn(faces,d.layout)&&validHex(d.base)&&validHex(d.primary)&&validHex(d.secondary)?d:defaultDesign
}
export const rgb=(hex:string)=>[1,3,5].map(start=>parseInt(hex.slice(start,start+2),16))
export const hex=(channels:number[])=>'#'+channels.map(c=>Math.round(Math.max(0,Math.min(255,c))).toString(16).padStart(2,'0')).join('').toUpperCase()
const mix=(a:string,b:string,t:number)=>{
 const target=rgb(b)
 return hex(rgb(a).map((v,i)=>v+(target[i]-v)*t))
}
const luminance=(c:string)=>{
 const linear=rgb(c).map(v=>v/255).map(n=>n<=.04045?n/12.92:((n+.055)/1.055)**2.4)
 return .2126*linear[0]+.7152*linear[1]+.0722*linear[2]
}
const contrast=(a:string,b:string)=>{
 const l=luminance(a),r=luminance(b)
 return (Math.max(l,r)+.05)/(Math.min(l,r)+.05)
}
// Keep the saved colours intact. Adjust only their presentation when the
// chosen pair would leave labels unreadable. This also handles light bases.
export function deskColors(input?:DeskDesign){
 const d=safeDesign(input),base=d.base
 const edge=contrast(base,'#FFFFFF')>contrast(base,'#000000')?'#FFFFFF':'#000000'
 const light=edge==='#000000'
 const legible=(color:string,ratio=4.5)=>{
   if(contrast(color,base)>=ratio)return color
   for(let i=1;i<=20;i++){const candidate=mix(color,edge,i/20);if(contrast(candidate,base)>=ratio)return candidate}
   return edge
 }
 const ink=legible(light?'#111A28':'#F3F6FF',7)
 const surface=mix(base,edge,light?.055:.07)
 const cpu=legible(d.primary),ram=legible(d.secondary)
 return {adjusted:cpu!==d.primary||ram!==d.secondary,light,style:{
  '--face':base,'--ink':ink,'--legend':legible(mix(base,ink,.69)),'--divider':mix(base,ink,.15),
  '--plot':mix(base,ink,.14),'--dial':mix(base,ink,.18),'--control':surface,'--chip':mix(base,ink,.15),
  '--cpu':cpu,'--ram':ram,'--off':legible(light?'#AB3326':'#FFB09F'),'--warn':legible(light?'#89560A':'#F6CE90'),
  '--strong-cpu':legible(d.primary,3.3),'--strong-ram':legible(d.secondary,3.3),
  '--signal':mix(base,cpu,.12),'--memory':mix(base,ram,.12),colorScheme:light?'light':'dark'
 } as CSSProperties}
}
