export const widgetInfo={
 cpu:{name:'CPU',w:2,h:2},ram:{name:'RAM',w:2,h:2},history:{name:'Biểu đồ',w:4,h:1},
 network:{name:'Mạng',w:2,h:1},storage:{name:'Ổ đĩa và pin PC',w:2,h:1},
 music:{name:'Bài đang phát',w:4,h:2},quota:{name:'Hạn mức Codex',w:4,h:2},
 tools:{name:'Điều khiển nhanh',w:4,h:1},clock:{name:'Đồng hồ',w:4,h:1},
 speaker:{name:'Loa',w:1,h:1},mic:{name:'Mic',w:1,h:1},capture:{name:'Chụp ảnh',w:1,h:1}
} as const
export const musicNames={vinyl:'Đĩa than',tape:'Băng cassette',bars:'Cột nhịp',type:'Chữ lớn'}
export type MusicStyle=keyof typeof musicNames
export type Widget=keyof typeof widgetInfo
export type Orientation='portrait'|'landscape'
export type Tile={id:Widget;x:number;y:number;w:number;h:number}
export type Board={saving:boolean;keepAwake:boolean;style:MusicStyle;portrait?:Tile[];landscape?:Tile[]}
export const boardKey=(host:string)=>'umi:desk:1:'+host
export const columns=(o:Orientation)=>o==='landscape'?8:4
export const rowLimit=36
export const widgetIds=Object.keys(widgetInfo) as Widget[]
const actions=['speaker','mic','capture'] as const
export const isAction=(id:Widget)=>actions.some(name=>name===id)
export const minWidth=(id:Widget)=>isAction(id)?1:id==='quota'?3:2
export const minHeight=(id:Widget)=>id==='quota'?2:1
const clamp=(n:number,lo:number,hi:number)=>Math.max(lo,Math.min(hi,n))
const overlaps=(a:Tile,b:Tile)=>a.x<b.x+b.w&&a.x+a.w>b.x&&a.y<b.y+b.h&&a.y+a.h>b.y
export function defaultTiles(orientation:Orientation,clock:boolean):Tile[]{
 const wide=orientation==='landscape',h=wide?3:2,x=wide?4:0,y=wide?0:4
 return [
  {id:'cpu',x:0,y:0,w:2,h},{id:'ram',x:2,y:0,w:2,h},
  {id:clock?'clock':'history',x:0,y:h,w:4,h:1},
  {id:'network',x:0,y:h+1,w:2,h:1},{id:'storage',x:2,y:h+1,w:2,h:1},
  {id:'music',x,y,w:4,h:2},{id:'quota',x,y:y+2,w:4,h:2},{id:'tools',x,y:y+4,w:4,h:1}
 ]
}
function validTiles(value:unknown,cols:number):Tile[]|undefined{
 if(!Array.isArray(value)||!value.length||value.length>widgetIds.length)return
 const tiles:Tile[]=[]
 for(const t of value){
  if(!t||typeof t.id!=='string'||!Object.hasOwn(widgetInfo,t.id))return
  const {id,x,y,w,h}=t
  if(![x,y,w,h].every(Number.isInteger)||x<0||y<0||w<minWidth(id)||h<minHeight(id)||h>6||x+w>cols||y+h>rowLimit||
    tiles.some(other=>other.id===id||overlaps(t,other)))return
  tiles.push({id,x,y,w,h})
 }
 if(tiles.some(t=>t.id==='tools')&&tiles.some(t=>isAction(t.id)))return
 return tiles
}
export function readBoard(host:string):Board{
 const initial:Board={saving:true,keepAwake:false,style:'vinyl'}
 try{
  const raw=localStorage.getItem(boardKey(host))
  if(!raw||raw.length>4096)return initial
  const b=JSON.parse(raw)
  return {saving:b.saving!==false,keepAwake:b.keepAwake===true,
   style:typeof b.style==='string'&&Object.hasOwn(musicNames,b.style)?b.style:'vinyl',
   portrait:validTiles(b.portrait,4),landscape:validTiles(b.landscape,8)}
 }catch{return initial}
}
export function saveBoard(host:string,board:Board):boolean{
 try{localStorage.setItem(boardKey(host),JSON.stringify(board));return true}catch{return false}
}
export const boardHeight=(tiles:Tile[])=>Math.max(1,...tiles.map(t=>t.y+t.h))
function vacancy(others:Tile[],tile:Tile,cols:number):Tile|undefined{
 for(let y=0;y<=rowLimit-tile.h;y++)for(let x=0;x<=cols-tile.w;x++){
  const test={...tile,x,y}
  if(!others.some(o=>overlaps(o,test)))return test
 }
}
export function addWidget(tiles:Tile[],id:Widget,cols:number){
 if(tiles.some(t=>t.id===id))return tiles
 if(isAction(id)&&tiles.some(t=>t.id==='tools'))return tiles
 const base=id==='tools'?tiles.filter(t=>!isAction(t.id)):tiles
 const {w,h}=widgetInfo[id]
 const tile=vacancy(base,{id,x:0,y:0,w,h},cols)
 return tile?[...base,tile]:tiles
}
export function splitTools(tiles:Tile[],cols:number):Tile[]{
 const strip=tiles.find(t=>t.id==='tools')
 if(!strip)return tiles
 const placed=tiles.filter(t=>t.id!=='tools')
 const unit=Math.max(1,Math.floor(strip.w/3))
 for(const [i,id] of actions.entries()){
  const tile={id,x:strip.x+unit*i,y:strip.y,w:i===2?Math.max(1,strip.w-2*unit):unit,h:strip.h}
  const next=tile.x+tile.w<=cols&&!placed.some(t=>overlaps(t,tile))?tile:vacancy(placed,tile,cols)
  if(!next)return tiles
  placed.push(next)
 }
 return placed
}
// The grabbed tile wins its exact snapped position. Equal rectangles swap.
// Park only displaced neighbours, preferring the hole left by the gesture.
export function placeTile(tiles:Tile[],next:Tile,cols:number):Tile[]{
 const old=tiles.find(t=>t.id===next.id)
 if(!old)return tiles
 const w=clamp(next.w,minWidth(next.id),cols),h=clamp(next.h,minHeight(next.id),6)
 const target={id:next.id,w,h,x:clamp(next.x,0,cols-w),y:clamp(next.y,0,rowLimit-h)}
 const rest=tiles.filter(t=>t!==old),hit=rest.filter(t=>overlaps(t,target))
 const placed=[target,...rest.filter(t=>!hit.includes(t))]
 for(const t of hit){
  const back={...t,x:old.x,y:old.y}
  const found=back.x+t.w<=cols&&back.y+t.h<=rowLimit&&!placed.some(a=>overlaps(a,back))?back:vacancy(placed,t,cols)
  if(!found)return tiles
  placed.push(found)
 }
 return tiles.map(t=>placed.find(p=>p.id===t.id)!)
}
export function pack(tiles:Tile[],cols:number):Tile[]{
 const out:Tile[]=[]
 for(const tile of [...tiles].sort((a,b)=>a.y-b.y||a.x-b.x)){
  const t=vacancy(out,tile,cols)
  if(!t)return tiles
  out.push(t)
 }
 return out
}
