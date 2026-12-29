import {useId} from 'react'

// Both bodies, cutouts, controls and symbols share unskewed local coordinates.
// The keyboard extends equally at either side of the screen's centre line.
export function Landscape({connected=false,small=false}:{connected?:boolean;small?:boolean}){
 const uid=useId().replaceAll(':','')
 const id=(name:string)=>uid+name
 const fill=(name:string)=>'url(#'+id(name)+')'
 const accent=connected?'#77efd6':'#c7b8ff'
 const active=connected?'#38cfaf':'#9475ff'
 return <svg className={'artwork'+(small?' compact':'')} viewBox="0 0 600 310" preserveAspectRatio="xMidYMid meet" aria-hidden="true">
  <defs>
   <linearGradient id={id('metal')} x1="0" y1="0" x2="0.1" y2="1">
    <stop stopColor="#ddd8ff"/><stop offset=".35" stopColor="#9185c2"/><stop offset="1" stopColor="#5c5386"/>
   </linearGradient>
   <linearGradient id={id('deck')} x1="0" x2="0" y1="0" y2="1">
    <stop stopColor="#6e6498"/><stop offset="1" stopColor="#b6addc"/>
   </linearGradient>
   <linearGradient id={id('screen')} x1="0" y1="0" x2=".85" y2="1">
    <stop stopColor="#51448f"/><stop offset=".58" stopColor="#2c2758"/><stop offset="1" stopColor="#1b1d3d"/>
   </linearGradient>
   <radialGradient id={id('halo')}><stop stopColor="#8065f4" stopOpacity=".24"/><stop offset="1" stopColor="#8261ee" stopOpacity="0"/></radialGradient>
   <radialGradient id={id('pulse')}><stop stopColor={active} stopOpacity=".38"/><stop offset="1" stopColor={active} stopOpacity="0"/></radialGradient>
   <radialGradient id={id('shadow')}><stop stopColor="#0c1027" stopOpacity=".67"/><stop offset="1" stopColor="#0c1027" stopOpacity="0"/></radialGradient>
   <clipPath id={id('computer')}><rect x="8" y="8" width="238" height="148" rx="6"/></clipPath>
   <clipPath id={id('handset')}><rect x="6" y="6" width="88" height="184" rx="15"/></clipPath>
  </defs>
  <ellipse cx="298" cy="153" rx="296" ry="153" fill={fill('halo')}/>
  <g fill="none" stroke="#a69aea" strokeWidth="1">
    <ellipse cx="297" cy="160" rx="283" ry="108" opacity=".13"/>
    <ellipse cx="297" cy="160" rx="261" ry="132" strokeDasharray="2 8" opacity=".22"/>
  </g>
  {[[53,110],[88,35],[262,31],[353,68],[416,96],[430,232],[519,263],[563,178],[367,260],[60,184],[187,273],[561,73]].map(([x,y],i)=>
    <g key={i} transform={'translate('+x+' '+y+')'} opacity={i%3===0?.84:.6}>
     {i%3===0?<path d="M0-5Q.6-.6 5 0Q.6.6 0 5Q-.6.6-5 0Q-.6-.6 0-5" fill="#dcd4ff"/>:<circle r={i%2===0?1.7:1.2} fill={i%2?accent:'#fff'}/>}
    </g>)}
  <ellipse cx="198" cy="249" rx="178" ry="17" fill={fill('shadow')}/>
  <ellipse cx="498" cy="243" rx="81" ry="14" fill={fill('shadow')}/>
  <g transform="translate(71 52)" data-device="laptop">
    <rect x="0" y="0" width="254" height="164" rx="13" fill="#1c1a34" stroke={fill('metal')} strokeWidth="3.6"/>
    <g clipPath={fill('computer')}>
     <rect x="8" y="8" width="238" height="148" fill={fill('screen')}/>
     <path d="M8 8H185L97 156H8Z" fill="#e0d7ff" opacity=".045"/>
     <ellipse cx="127" cy="82" rx="100" ry="74" fill={fill('halo')}/>
     <g transform="translate(127 82)" fill="none" strokeLinecap="round" strokeLinejoin="round" strokeWidth="8">
      <path d="M-29-18-10 0-29 18" stroke="#f7f4ff"/><path d="M1 18H29" stroke={accent}/>
     </g>
    </g>
    <circle cx="127" cy="4" r="1.55" fill="#b3a7e2"/>
    <rect x="39" y="161" width="176" height="6" rx="3" fill="#3d365f"/>
    <path d="M0 165H254L278 188Q281 191 277 192H-23Q-27 191-24 188Z" fill={fill('deck')} stroke="#b9afe4" strokeWidth="1.5" strokeLinejoin="round"/>
    {[0,1,2].map(row=><g key={row} fill="#453d67" opacity=".94">
      {Array.from({length:14},(_,col)=>{
        const pitch=15+row*.7
        return <rect key={col} x={127-7*pitch+col*pitch+1.25} y={168+row*4.1} width={pitch-2.5} height="2.8" rx=".95"/>
      })}
    </g>)}
    <path d="M99 182H155L159 189H95Z" fill="#a89ed3" stroke="#796ea3" strokeWidth="1" strokeLinejoin="round"/>
    <path d="M-25 192H279Q278 199 268 199H-14Q-24 199-25 192" fill="#726896" stroke="#b0a6db" strokeWidth="1.4"/>
    <path d="M104 192H150Q149 195 144 195H110Q105 195 104 192" fill="#433e66"/>
   </g>
   <g transform="translate(448 44)" data-device="phone">
    <path d="M-2 40V55M-2 62V77M102 56V81" stroke="#b2a7e3" strokeWidth="3" strokeLinecap="round"/>
    <rect width="100" height="196" rx="21" fill="#18172f" stroke={fill('metal')} strokeWidth="3.6"/>
    <g clipPath={fill('handset')}>
     <rect x="6" y="6" width="88" height="184" fill={fill('screen')}/>
     <path d="M6 6H94L6 165Z" fill="#dedaff" opacity=".05"/>
     <circle cx="50" cy="98" r="44" fill={fill('pulse')}/>
     <g transform="translate(17 69) scale(.5)">
       <path fill="#c0b6ff" d="M26 48C26 36 35 27 47 27H51V67C51 84 61 92 77 91L68 102C43 104 26 90 26 67Z"/>
       <path fill={accent} d="M26 65C29 79 39 85 51 85C64 85 72 77 76 66L81 53C92 51 101 57 98 68L95 77C89 94 76 103 58 103C38 103 25 88 26 65Z"/>
       <path fill="#f3ffff" d="M92 13Q94 29 112 33Q94 36 92 53Q89 36 72 33Q89 29 92 13Z"/>
     </g>
    </g>
    <rect x="36" y="10" width="28" height="6" rx="3" fill="#191932"/>
    <rect x="34" y="182" width="32" height="2.5" rx="1.25" fill="#c3b9ed"/>
   </g>
   <g transform="translate(386.5 142)">
    <path className="data-line" d="M-60 0H60" stroke={accent} strokeWidth="2.4" strokeDasharray="4 7" strokeLinecap="round"/>
    {[-60,60].map(x=><g key={x}><circle cx={x} r="11" fill={fill('pulse')}/><circle cx={x} r="3" fill={accent}/></g>)}
    <circle r="40" fill={fill('pulse')}/><circle r="19" fill="#292747" stroke={accent} strokeWidth="1.6"/>
    {connected?<path d="m-8 0 5 5L8-6" fill="none" stroke={accent} strokeLinecap="round" strokeLinejoin="round" strokeWidth="3.6"/>:
     <g fill={accent}>{[-7,0,7].map(x=><circle key={x} cx={x} r="2"/>)}</g>}
   </g>
 </svg>
}
