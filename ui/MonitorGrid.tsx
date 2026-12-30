import {useEffect,useRef,useState,type CSSProperties,type PointerEvent,type ReactNode} from 'react'
import {createPortal} from 'react-dom'
import {ArrowDown,ArrowLeft,ArrowRight,ArrowUp,Check,ChevronsDownUp,Grip,LayoutGrid,Minus,MoveDiagonal2,Plus,RotateCcw,RotateCw,Trash2,Undo2,X} from 'lucide-react'
import {Button,GroupTitle,IconButton,Sheet} from './Shared'
import {addWidget,boardHeight,columns,defaultTiles,isAction,minHeight,minWidth,pack,placeTile,rowLimit,splitTools,widgetIds,widgetInfo,
 type Board,type Orientation,type Tile,type Widget} from './deskGrid'
import {MusicChoices} from './MusicCard'

type Content=Record<Widget,ReactNode>
type GridProps={tiles:Tile[];orientation:Orientation;contents:Content}
type Editing={change:(t:Tile[])=>void;options:(t:Tile)=>void}
type Drag={startX:number;startY:number;slide:number;tile:Tile;items:Tile[];width:number;height:number;size:boolean;pointer:number;scroller:HTMLElement}
export function MonitorGrid({tiles,orientation,contents,editing}:GridProps&{editing?:Editing}){
 const grid=useRef<HTMLDivElement>(null),gesture=useRef<Drag|undefined>(undefined)
 const [ghost,preview]=useState<Tile[]>()
 const cols=columns(orientation),shown=ghost||tiles
 const [moving,focus]=useState<Widget>()
 const frame=useRef(0),cursor=useRef({x:0,y:0})
 const finish=()=>{
   if(!gesture.current)return
   gesture.current=undefined;cancelAnimationFrame(frame.current);preview(undefined);focus(undefined)
 }
 useEffect(()=>{finish();return()=>cancelAnimationFrame(frame.current)},[orientation])
 function begin(e:PointerEvent<HTMLElement>,tile:Tile,size:boolean){
  if(!editing||!grid.current||gesture.current||!e.isPrimary||e.button!==0)return
  const scroller=grid.current.closest<HTMLElement>('.desk-scroll')
  if(!scroller)return
  const css=getComputedStyle(grid.current),gap=parseFloat(css.columnGap)
  const width=(grid.current.clientWidth+gap)/cols,height=parseFloat(css.gridAutoRows)+parseFloat(css.rowGap)
  if(!Number.isFinite(height)||!Number.isFinite(width))return
  e.currentTarget.setPointerCapture(e.pointerId)
  cursor.current={x:e.clientX,y:e.clientY}
  gesture.current={tile,items:tiles,startX:e.clientX,startY:e.clientY,slide:scroller.scrollTop,width,height,size,pointer:e.pointerId,scroller}
  focus(tile.id)
 }
 function snapped(g:Drag){
  const {x,y}=cursor.current
  const dx=Math.round((x-g.startX)/g.width),dy=Math.round((y-g.startY+g.scroller.scrollTop-g.slide)/g.height)
  const t=g.tile
  const next=g.size?{...t,w:Math.min(cols-t.x,t.w+dx),h:Math.min(rowLimit-t.y,t.h+dy)}:
   {...t,x:t.x+dx,y:Math.min(t.y+dy,boardHeight(g.items)+1)}
  return placeTile(g.items,next,cols)
 }
 function move(e:PointerEvent<HTMLElement>){
  const g=gesture.current
  if(!g||g.pointer!==e.pointerId)return
  cursor.current={x:e.clientX,y:e.clientY}
  cancelAnimationFrame(frame.current)
  const update=()=>{
   if(g!==gesture.current)return
   preview(snapped(g))
   const r=g.scroller.getBoundingClientRect(),y=cursor.current.y
   const speed=y<r.top+90?-7:y>r.bottom-42?7:0
   if(speed){
    const before=g.scroller.scrollTop
    g.scroller.scrollTop+=speed
    if(before!==g.scroller.scrollTop)frame.current=requestAnimationFrame(update)
   }
  }
  frame.current=requestAnimationFrame(update)
 }
 const bind=(tile:Tile,size:boolean)=>({
   onPointerDown:(e:PointerEvent<HTMLButtonElement>)=>begin(e,tile,size),onPointerMove:move,
   onPointerCancel:()=>finish(),onLostPointerCapture:()=>finish(),
   onPointerUp:(e:PointerEvent<HTMLButtonElement>)=>{
    const g=gesture.current
    if(!g||g.pointer!==e.pointerId)return
    cursor.current={x:e.clientX,y:e.clientY}
    const result=snapped(g)
    finish()
    if(result.some((t,i)=>t.x!==tiles[i].x||t.y!==tiles[i].y||t.w!==tiles[i].w||t.h!==tiles[i].h))editing?.change(result)
   },
   onClick:(e:React.MouseEvent)=>{if(!e.detail)editing?.options(tile)}
 })
 return <div ref={grid} className={'desk-grid'+(editing?' arranging':'')} data-orientation={orientation}
   style={{'--columns':cols,'--rows':orientation==='landscape'?5:9} as CSSProperties}>
  {shown.map(t=>{
   const title=widgetInfo[t.id].name,active=moving===t.id
   return <div key={t.id} className={'desk-tile tile-'+t.id+(active?' moving':'')} data-widget={t.id} data-size={t.w+'x'+t.h}
    style={{gridColumn:(t.x+1)+' / span '+t.w,gridRow:(t.y+1)+' / span '+t.h}}>
    <div className="tile-content" inert={!!editing}>{contents[t.id]}</div>
    {editing&&<div className="tile-handles">
      <button type="button" className="tile-move" aria-label={'Di chuyển '+title} {...bind(t,false)}><Grip/></button>
      <button type="button" className="tile-options" aria-label={'Tùy chỉnh '+title} onClick={()=>editing.options(t)}>
       <span>{active?t.w+' × '+t.h:title}</span></button>
      <button type="button" className="tile-resize" aria-label={'Đổi kích thước '+title} {...bind(t,true)}><MoveDiagonal2/></button>
    </div>}
   </div>
  })}
 </div>
}
type EditorProps={initial:Board;orientation:Orientation;clock:boolean;save:(b:Board)=>boolean;cancel:()=>void;flip?:()=>void;contents:Content;preview:(style:Board['style'])=>ReactNode}
export function GridEditor({initial,orientation,clock,save,cancel,flip,contents,preview}:EditorProps){
 const [board,update]=useState(initial),[history,remember]=useState<Board[]>([])
 const [sheet,open]=useState<Widget|'add'>(),[issue,warn]=useState('')
 const cols=columns(orientation),tiles=board[orientation]||defaultTiles(orientation,clock)
 const tile=tiles.find(t=>t.id===sheet)
 const grouped=tiles.some(t=>t.id==='tools')
 const panel=sheet&&document.querySelector('.phone-shell')
 const gridRef=useRef<HTMLDivElement>(null)
 const close=()=>open(undefined)
 const apply=(next:Board)=>{remember(h=>[...h.slice(-24),board]);update(next);warn('')}
 const change=(items:Tile[])=>apply({...board,[orientation]:items})
 const undo=()=>{if(history.length){update(history.at(-1)!);remember(h=>h.slice(0,-1));warn('')}}
 const edit=(patch:Partial<Tile>)=>{if(tile)change(placeTile(tiles,{...tile,...patch},cols))}
 const commit=()=>{if(save(board))cancel();else warn('Chưa thể lưu bố cục trên điện thoại.')}
 const add=(id:Widget)=>{
  const next=addWidget(tiles,id,cols)
  if(next===tiles){warn('Lưới đã đầy. Hãy thu gọn một tiện ích.');close();return}
  change(next);close()
  requestAnimationFrame(()=>gridRef.current?.querySelector('[data-widget="'+id+'"]')?.scrollIntoView({block:'nearest'}))
 }
 useEffect(()=>{close()},[orientation])
 return <>
  <div className="grid-toolbar">
   <IconButton label="Hủy chỉnh sửa" onClick={cancel}><X/></IconButton>
   <strong>{orientation==='portrait'?'Lưới dọc':'Lưới ngang'}</strong>
   <IconButton label="Hoàn tác" disabled={!history.length} onClick={undo}><Undo2/></IconButton>
   {flip&&<IconButton label="Xoay màn hình" onClick={flip}><RotateCw/></IconButton>}
   <IconButton label="Thêm và sắp xếp" onClick={()=>open('add')}><Plus/></IconButton>
   <button type="button" className="grid-save" onClick={commit}><Check/>Lưu</button>
  </div>
  <div className="grid-guide"><Grip/>Kéo để di chuyển <MoveDiagonal2/>Kéo góc để đổi cỡ</div>
  {issue&&<p className="grid-issue" role="alert">{issue}</p>}
  <div ref={gridRef} className="grid-work">
   <MonitorGrid orientation={orientation} tiles={tiles} contents={{...contents,music:preview(board.style)}} editing={{change,options:t=>open(t.id)}}/>
  </div>
  <button className="grid-add" type="button" onClick={()=>open('add')}><Plus/>Thêm tiện ích</button>
  {panel&&createPortal(sheet==='add'?<Sheet title="Sắp xếp tiện ích" close={close} icon={<LayoutGrid/>}>
   <p className="fine">Bố cục dọc và ngang được lưu riêng. Chạm tên một ô để đổi cỡ hoặc ẩn.</p>
   <div className="widget-library">{widgetIds.filter(id=>!(grouped&&isAction(id))&&!(id==='tools'&&tiles.some(t=>isAction(t.id)))).map(id=>{
    const used=tiles.some(t=>t.id===id)
    return <button type="button" key={id} aria-label={(used?'Chỉnh ':'Thêm ')+widgetInfo[id].name}
      onClick={()=>used?open(id):add(id)}>{used?<Check/>:<Plus/>}{widgetInfo[id].name}</button>
   })}</div>
   <Button className="full" onClick={()=>{change(pack(tiles,cols));close()}}><ChevronsDownUp/>Xếp gọn khoảng trống</Button>
   <Button className="full" onClick={()=>{apply({...board,[orientation]:undefined});close()}}><RotateCcw/>Khôi phục lưới mặc định</Button>
  </Sheet>:tile&&<Sheet title={widgetInfo[tile.id].name} close={close} icon={<LayoutGrid/>}>
    <div className="grid-options">
     <span>Chiều rộng <b>{tile.w} / {cols}</b></span>
     <IconButton label="Thu hẹp" disabled={tile.w<=minWidth(tile.id)} onClick={()=>edit({w:tile.w-1})}><Minus/></IconButton>
     <IconButton label="Mở rộng" disabled={tile.w>=cols} onClick={()=>edit({w:tile.w+1})}><Plus/></IconButton>
     <span>Chiều cao <b>{tile.h} / 6</b></span>
     <IconButton label="Giảm chiều cao" disabled={tile.h<=minHeight(tile.id)} onClick={()=>edit({h:tile.h-1})}><Minus/></IconButton>
     <IconButton label="Tăng chiều cao" disabled={tile.h>=6} onClick={()=>edit({h:tile.h+1})}><Plus/></IconButton>
    </div>
    <div className="grid-arrows">
     <IconButton label="Sang trái" disabled={tile.x===0} onClick={()=>edit({x:tile.x-1})}><ArrowLeft/></IconButton>
     <IconButton label="Lên trên" disabled={tile.y===0} onClick={()=>edit({y:tile.y-1})}><ArrowUp/></IconButton>
     <IconButton label="Xuống dưới" disabled={tile.y+tile.h>=rowLimit} onClick={()=>edit({y:tile.y+1})}><ArrowDown/></IconButton>
     <IconButton label="Sang phải" disabled={tile.x+tile.w>=cols} onClick={()=>edit({x:tile.x+1})}><ArrowRight/></IconButton>
    </div>
    {tile.id==='music'&&<><GroupTitle>Kiểu hiển thị nhạc</GroupTitle><MusicChoices style={board.style} set={style=>apply({...board,style})}/></>}
    {tile.id==='tools'&&<Button className="full" onClick={()=>{
      const next=splitTools(tiles,cols)
      if(next===tiles)warn('Hãy tạo thêm khoảng trống để tách các nút.')
      else change(next)
      close()
    }}><LayoutGrid/>Tách loa, mic và chụp ảnh</Button>}
    {isAction(tile.id)&&<Button className="full" onClick={()=>add('tools')}><LayoutGrid/>Gộp ba nút thành một hàng</Button>}
    <Button className="full red" disabled={tiles.length===1} onClick={()=>{change(tiles.filter(t=>t.id!==tile.id));close()}}><Trash2/>Ẩn tiện ích</Button>
    <Button className="primary full" onClick={close}>Xong</Button>
  </Sheet>,panel)}
 </>
}
