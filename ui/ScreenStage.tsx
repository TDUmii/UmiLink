import {useEffect,useRef,useState,type PointerEvent,type RefObject} from 'react'
import {LoaderCircle,Minus,MousePointer2,Plus,Scan} from 'lucide-react'
import {IconButton} from './Shared'

export type Frame={width:number;height:number;x:number;y:number}
export type Tool='touch'|'drag'|'pan'
type Point={x:number;y:number}
type Zoom={scale:number;x:number;y:number}
const reset:Zoom={x:0,y:0,scale:1}
const distance=(a:Point,b:Point)=>Math.hypot(a.x-b.x,a.y-b.y)
const middle=(a:Point,b:Point)=>({x:(a.x+b.x)/2,y:(a.y+b.y)/2})
const clamp=(n:number,max:number)=>Math.min(max,Math.max(-max,n))
type Stroke={at:number;start:Point;view:Zoom;pinch?:number;cancelled?:boolean;moved?:boolean}

export function ScreenStage({canvas,frame,tool,control,input,waiting}:{
 canvas:RefObject<HTMLCanvasElement|null>;frame?:Frame;tool:Tool;control:boolean
 input:(data:Record<string,unknown>)=>void;waiting:boolean
}){
 const box=useRef<HTMLDivElement>(null),picture=useRef<HTMLDivElement>(null)
 const [size,measure]=useState({width:0,height:0})
 const [zoom,set]=useState(reset)
 const points=useRef(new Map<number,Point>()),gesture=useRef<Stroke|undefined>(undefined)
 const [mark,flash]=useState<(Point&{at:number})>()
 const [trail,trace]=useState<{a:Point;b:Point}>()
 const base=frame?Math.min(size.width/frame.width,size.height/frame.height):0
 const width=(frame?.width||0)*base,height=(frame?.height||0)*base
 const limit=(z:Zoom)=>({scale:z.scale,x:clamp(z.x,Math.max(0,(width*z.scale-size.width)/2)),
    y:clamp(z.y,Math.max(0,(height*z.scale-size.height)/2))})
 const view=limit(zoom)
 const clear=()=>{gesture.current=undefined;points.current.clear();trace(undefined)}
 useEffect(()=>{
   const elem=box.current!
   const observer=new ResizeObserver(()=>{measure({width:elem.clientWidth,height:elem.clientHeight});clear()})
   observer.observe(elem);return()=>observer.disconnect()
 },[])
 useEffect(()=>{clear()},[tool,control])
 function local(e:PointerEvent):Point{
   const r=box.current!.getBoundingClientRect()
   return {x:e.clientX-r.left-r.width/2,y:e.clientY-r.top-r.height/2}
 }
 // Use the transformed image bounds, never the padded stage. Do not turn a
 // gesture starting in the letterbox into a click on the nearest edge.
 function target(pt:Point){
   const r=picture.current!.getBoundingClientRect(),b=box.current!.getBoundingClientRect()
   const x=(pt.x+b.left+b.width/2-r.left)/r.width,y=(pt.y+b.top+b.height/2-r.top)/r.height
   if(!Number.isFinite(x+y)||x<0||y<0||x>1||y>1)return
   return {x:Math.round(x*10000),y:Math.round(y*10000)}
 }
 function zoomTo(v:Zoom,n:number,from:Point={x:0,y:0},to=from){
   const scale=Math.min(6,Math.max(1,n)),factor=scale/v.scale
   set(limit({scale,x:to.x-(from.x-v.x)*factor,y:to.y-(from.y-v.y)*factor}))
 }
 function down(e:PointerEvent<HTMLDivElement>){
   if(!frame||e.button!==0)return
   e.currentTarget.setPointerCapture(e.pointerId)
   const list=points.current;list.set(e.pointerId,local(e))
   const [a,b]=[...list.values()]
   if(list.size===1)gesture.current={at:performance.now(),start:a,view}
   else if(list.size===2){trace(undefined);gesture.current={at:0,start:middle(a,b),view,pinch:Math.max(8,distance(a,b)),cancelled:true}}
   else gesture.current=undefined
 }
 function move(e:PointerEvent<HTMLDivElement>){
   const g=gesture.current,list=points.current
   if(!g||!list.has(e.pointerId))return
   const pt=local(e);list.set(e.pointerId,pt)
   if(list.size===2&&g.pinch){
     const [a,b]=[...list.values()]
     zoomTo(g.view,g.view.scale*distance(a,b)/g.pinch,g.start,middle(a,b))
   }else if(list.size===1&&!g.cancelled){
     if(distance(pt,g.start)>8)g.moved=true
     if(!control||tool==='pan')zoomTo(g.view,g.view.scale,g.start,pt)
     else if(tool==='drag'&&g.moved)trace({a:g.start,b:pt})
   }
 }
 function up(e:PointerEvent<HTMLDivElement>){
   const g=gesture.current,list=points.current
   if(!list.delete(e.pointerId))return
   if(list.size)return
   gesture.current=undefined;trace(undefined)
   if(!g||g.cancelled||!control||tool==='pan'||!frame||waiting)return
   const pt=local(e),start=target(g.start),end=target(pt)
   if(!start||!end)return
   const dx=pt.x-g.start.x,dy=pt.y-g.start.y
   if(distance(pt,g.start)<=8&&!g.moved){
     if(tool==='drag')return
     input({...start,action:performance.now()-g.at>=480?'right':'click'})
   }else if(tool==='drag'&&distance(pt,g.start)>8)input({...start,action:'drag',toX:end.x,toY:end.y})
   else if(Math.abs(dy)>13&&Math.abs(dy)>Math.abs(dx))input({...start,action:'scroll',steps:Math.sign(dy)*Math.min(6,Math.max(1,Math.round(Math.abs(dy)/36)))})
   else return
   flash({...end,at:performance.now()})
 }
 return <div className="screen-stage">
  <div ref={box} className="screen-touch" onPointerDown={down} onPointerMove={move} onPointerUp={up}
    onPointerCancel={clear} onLostPointerCapture={e=>{if(points.current.has(e.pointerId))clear()}} onContextMenu={e=>e.preventDefault()}>
   <div className="screen-picture" ref={picture} style={{width:width*view.scale,height:height*view.scale,
      left:size.width/2+view.x-width*view.scale/2,top:size.height/2+view.y-height*view.scale/2}}>
    <canvas ref={canvas} aria-label="Hình trực tiếp từ PC"/>
    {frame&&frame.x>=0&&frame.y>=0&&<MousePointer2 className="screen-pointer" style={{left:frame.x/100+'%',top:frame.y/100+'%'}}/>}
    {mark&&<i className="screen-pulse" key={mark.at} style={{left:mark.x/100+'%',top:mark.y/100+'%'}}/>}
   </div>
   {trail&&<svg className="screen-trail"><line x1={trail.a.x+size.width/2} y1={trail.a.y+size.height/2} x2={trail.b.x+size.width/2} y2={trail.b.y+size.height/2}/></svg>}
   {!frame&&<div className="screen-wait" role="status"><LoaderCircle className="spin"/>Đang lấy hình từ PC…</div>}
  </div>
  {frame&&<div className="screen-zoom">
   <IconButton label="Thu nhỏ ảnh PC" disabled={view.scale<=1} onClick={()=>zoomTo(view,view.scale/1.45)}><Minus/></IconButton>
   <button type="button" aria-label="Vừa màn hình" onClick={()=>set(reset)}>{view.scale<=1?<Scan/>:Math.round(view.scale*100)+'%'}</button>
   <IconButton label="Phóng to ảnh PC" disabled={view.scale>=6} onClick={()=>zoomTo(view,view.scale*1.45)}><Plus/></IconButton>
  </div>}
 </div>
}
