import { paths } from './icon-paths.js';
import { emblems, shortcuts, iconNames } from './icons.js';
const byId=id=>document.getElementById(id);
const symbols={
  brand:'<path d="M1 22 13 2l3.1 5.2L7.2 22H1Zm9.7 0 9-15 9 15h-6.1l-2.9-4.9-3 4.9h-6Z" fill="currentColor" stroke="none"/>',
  update:'<path d="M12 3v12m-5-5 5 5 5-5M4 16v4h16v-4"/>',
  dark:'<path d="M20.5 14.8a9 9 0 0 1-11.3-11.3 9 9 0 1 0 11.3 11.3Z"/>',
  light:'<circle cx="12" cy="12" r="4.3"/><path d="M12 1.7v2.1M12 20.2v2.1M1.7 12h2.1m16.4 0h2.1M4.7 4.7l1.5 1.5m11.6 11.6 1.5 1.5m0-14.6-1.5 1.5M6.2 17.8l-1.5 1.5"/>',
  search:'<circle cx="10.5" cy="10.5" r="7"/><path d="m16 16 5 5"/>',
  grid:'<rect x="3" y="3" width="7" height="7" rx="1.7"/><rect x="14" y="3" width="7" height="7" rx="1.7"/><rect x="3" y="14" width="7" height="7" rx="1.7"/><rect x="14" y="14" width="7" height="7" rx="1.7"/>',
  close:'<path d="M5 5l14 14m0-14L5 19"/>',
  pin:'<path d="M7.5 3h9v2l-1 1v4.5l3 3v1.75h-13V13.5l3-3V6l-1-1zM12 15.25V21"/>',
  check:'<path d="m3 12 6 6 12-12"/>',
  grip:'<g fill="currentColor" stroke="none">'+[5,12,19].flatMap(y=>[9,15].map(x=>'<circle cx="'+x+'" cy="'+y+'" r="1.48"/>')).join('')+'</g>',
  plus:'<path d="M12 4v16M4 12h16"/>',
  history:'<path d="M3 4v5h5M3.55 9a9 9 0 1 1 .15 6.4M12 7.5V12l3.4 2.2"/>',
  right:'<path d="M4 12h16m-6-6 6 6-6 6"/>',
  account:'<circle cx="12" cy="8" r="3.5"/><path d="M4.5 21a7.5 7.5 0 0 1 15 0"/>',
  picture:'<rect x="3" y="4" width="18" height="16" rx="3"/><circle cx="8.5" cy="9" r="1.5"/><path d="m4 18 5-5 3 3 4.5-6 4.5 6"/>',
  last:'<path d="M5 20h14M12 4v12m-5.5-5.5L12 16l5.5-5.5"/>',
  retry:'<path d="M4.6 9a7.9 7.9 0 0 1 13-3L20 8.5M20 4v5h-5m4.4 6a7.9 7.9 0 0 1-13 3L4 15.5M4 20v-5h5"/>',
  restore:'<path d="M9 4.5 3.5 10 9 15.5M4 10h11.75a4.75 4.75 0 0 1 0 9.5H13"/>',
  back:'<path d="m10 5-7 7 7 7M3 12h17"/>',
};
const icon=(id,cls='')=>`<svg viewBox="0 0 ${id==='brand'?'30 24':'24 24'}" aria-hidden="true" class="${cls}">${symbols[id]}</svg>`;
const miniBrand=`<span class="brand">${icon('brand')}</span>`;
const escapeText=value=>String(value).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const labelText=value=>`<span class="ink">${escapeText(value)}</span>`;
const two=n=>String(n).padStart(2,'0');
const glyph=(action,symbol,label,cls='icon',flags='')=>`<button type="button" class="${cls}" data-do="${action}" title="${escapeText(label)}" aria-label="${escapeText(label)}" ${flags}>${icon(symbol)}</button>`;
export {icon, miniBrand, labelText, glyph, escapeText, two};
export const edgeLandscape = `<svg viewBox="0 0 74 44" preserveAspectRatio="xMidYMid slice" class="edge-landscape" aria-hidden="true">
  <path fill="currentColor" opacity=".10" d="M0 25 14 15 24 24 36 14 46 21 55 18 74 34V44H0Z"/>
  <path fill="currentColor" opacity=".36" d="m0 39 13-9 5-6 4 2 15-17 18 20 4-2 15 8v9H0Z"/>
  <path fill="currentColor" opacity=".33" d="m37 9 2 11 5 6-1-3 9 9 15 8h7v-5l-15-8-4 2Z"/>
  <path fill="currentColor" opacity=".82" d="m24 24 13-15-1 6-3 2-1 4-1-3zm14-12 5 5 6 8-7-6-2-4Z"/>
  <path fill="var(--base)" opacity=".8" d="m0 31 16 6 9-4 5 2 11-2 17 2 16-7v16H0Z"/>
  <path fill="currentColor" opacity=".22" d="m0 40 14-1 9 1zm26-2 30-1-4 2zm12 4 18-1 10 1z"/>
</svg>`;

function illustrations(){
  let seed=812;
  const rand=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
  const n=v=>Math.round(v*10)/10;
  const path=(d,fill='currentColor',opacity=1)=>`<path d="${d}" fill="${fill}" opacity="${opacity}" stroke="none"/>`;
  const line=(d,stroke='currentColor',w=1,opacity=1)=>`<path d="${d}" stroke="${stroke}" opacity="${opacity}" stroke-width="${w}" fill="none"/>`;
  const circle=(cx,cy,r,fill)=>`<circle cx="${cx}" cy="${cy}" r="${r}" class="disc" fill="${fill}" stroke="none"/>`;
  const paper='var(--snow,#edece3)',shadow='var(--rock,#24322f)',sun='var(--sun,#f57640)';
  function trees(start,end,height,scale){
    let out='';
    for(let x=start;x<end;x+=2+rand()*2.2){
      const base=height(x),h=(.3+rand()*.7)*scale(x),w=h*.13;
      out+=`M${n(x)} ${n(base-h)}l${-n(w*.7)} ${n(.55*h)}h${n(w*.3)}L${n(x-w)} ${n(base)}h${n(w*2)}l${-n(w*.63)} ${-n(h*.45)}h${n(w*.29)}Z`;
    }
    return path(out,shadow);
  }
  function ridge(points,shade,vertical=1){
    const yAt=x=>{
      const i=points.findIndex(pair=>pair[0]>=x);
      if(i<=0)return points[0][1];
      const [x0,y0]=points[i-1],[x1,y1]=points[i];
      return y0+(y1-y0)*(x-x0)/(x1-x0);
    };
    let edge='';
    for(let x=0;x<=300;x++){
      const y=yAt(x)+vertical*(Math.sin(x*.71)*1.3+Math.sin(x*2.7)*.4+rand()*2.5);
      edge+=`L${x} ${n(y)}`;
    }
    return path('M0 166'+edge+'V166Z',shadow,shade);
  }
  function hatch(id,d,rotation,step,stroke,width){
    return `<pattern id="${id}" width="${step}" height="${step}" patternUnits="userSpaceOnUse" patternTransform="rotate(${rotation})">${line('M0 0V'+step,stroke,width)}</pattern>`+path(d,'url(#'+id+')');
  }
  const sky=circle(212,51,31,sun)+line('M96 45h63m88 11h29M143 41h33M230 68h68',paper,1.3,.74);
  let peaks=sky;
  peaks+=ridge([[0,140],[94,82],[123,97],[184,60],[236,98],[283,56],[300,83]],.19);
  peaks+=ridge([[0,156],[83,109],[148,64],[180,100],[238,58],[273,89],[300,79]],.34);
  const silhouette='M0 161 36 127 54 123 75 106 86 103 104 85 115 96 139 70 146 69 168 39 175 35 180 24 198 47 205 70 219 80 239 66 256 87 264 86 278 97 300 92V164Z';
  peaks+=path(silhouette,paper);
  peaks+=hatch('snow-shade',silhouette,33,2.1,shadow,1.1);
  peaks+=path('M0 161 31 130 51 124 64 115 90 104 103 86 113 98 105 102 101 118 112 108 136 89 143 78 132 85 119 97 137 69 146 68 167 39 174 34 180 24 176 50 165 65 153 89 141 104 174 81 192 61 197 47 202 63 191 68 184 86 174 93 178 98 143 131 18 153Z',paper);
  peaks+=path('M180 24 185 40 186 50 181 47 171 66 159 76 170 57 175 51Z M180 24 198 47 205 70 217 81 203 73 202 82 195 63 189 60 196 80 187 68 184 58 176 75 165 83 180 52 187 55 184 36Z M146 69 165 43 159 57 147 74 144 73 132 89Z M239 66 239 77 218 96 235 85 244 78 253 98 260 111 272 103 261 88 257 86 249 79Z',shadow);
  peaks+=path('M10 158 54 123 73 110 86 103 104 86 88 110 81 109 71 123 81 117 113 99 108 107 126 95 120 106 135 103 160 76 139 111 116 127 158 113 174 94 166 119 184 95 213 86 202 91 194 108 237 70 225 90 248 84 225 114 254 110 300 84 300 160Z',shadow,.68);
  peaks+=hatch('mountain-lines','M52 157 128 117 172 91 181 75 193 82 193 94 241 68 250 97 270 87 300 92V161Z',-47,2.7,paper,1.6);
  let flakes='';
  for(let i=0;i<94;i++){
    const x=95+rand()*134,y=130-(x-100)*.29+12*Math.sin(x*.1)-rand()*25,h=3+rand()*8;
    flakes+=`M${n(x)} ${n(y)}l${-n(h*.82)} ${n(h)}`;
  }
  peaks+=line(flakes,paper,.85,.82);
  peaks+=ridge([[0,170],[43,143],[84,137],[130,119],[153,123],[182,132],[234,110],[255,111],[300,87]],.87,.6);
  peaks+=trees(135,300,x=>149-(x-135)*.31, x=>7+Math.pow((x-130)/170,3)*27);
  peaks+=path('M0 163Q96 156 155 140T300 99V165Z',shadow);
  let lake=circle(206,65,35,sun)+line('M65 70h111m27 6h60M231 80h37',paper,1.4);
  lake+=ridge([[0,145],[70,92],[110,105],[142,78],[210,113],[268,91],[300,93]],.18,.5);
  lake+=ridge([[0,146],[61,117],[88,104],[133,123],[210,113],[300,101]],.34,.4);
  lake+=trees(41,174,x=>135-11*Math.sin((x-39)*.022), x=>7+10*Math.sin(x*.022)**2);
  lake+=path('M20 141 79 120 145 124 218 119 300 108V164H0Z',paper);
  lake+=line('M43 136h124m-77-5h32m8-3h67m77-12h25M30 146h91m-63 7h127m-74-11h94m24 8h55',shadow,1.1,.64);
  lake+=trees(266,300,x=>123-(x-266)*.35,x=>18+(x-266)*1.55);
  lake+=path('M55 164Q146 146 162 150T300 112V164Z',shadow);
  const stones=[
    'M124 144Q112 130 145 122L199 113Q231 113 245 127C275 157 134 156 124 144Z',
    'M147 113C147 100 182 90 214 90Q247 91 252 102Q260 116 199 116C171 120 147 122 147 113Z',
    'M148 87C143 70 198 64 216 75Q235 89 206 90Q153 97 148 87Z',
    'M175 69Q164 65 179 56C194 45 222 48 216 61Q209 72 175 69Z',
    'M170 43Q173 31 189 31C209 30 206 42 195 46Q168 52 170 43Z'
  ];
  stones.forEach((stone,i)=>{
    lake+=line(stone,paper,3.8)+path(stone,shadow);
    lake+=hatch('stone-lines-'+i,stone,50,3,paper,1.3);
  });
  lake+=path('M118 140 134 134 185 133 212 120Q249 116 249 140L202 148 160 149Z M149 113 203 105 229 94Q253 92 252 107L216 114 161 117Z M151 88 185 83 204 73Q227 78 223 85L196 91 159 91Z M175 68 194 59 210 52Q222 65 194 69Z M172 46 184 42 195 33Q208 43 190 47Z',shadow);
  return `<symbol id="summit" viewBox="0 0 300 162">${peaks}</symbol><symbol id="cairn" viewBox="0 0 300 162">${lake}</symbol>`;
}
const drawArt=(id,cls='print')=>`<svg class="${cls}" aria-hidden="true" viewBox="0 0 300 162" preserveAspectRatio="xMaxYMax meet"><use href="#${id}"/></svg>`;
byId('art').innerHTML=illustrations();
// The editor, drag preview, widget and liquid surface use the same centred silhouettes.
const geometry={};
const scale=48/256;
const definitions=Object.entries(paths).map(([id,[x,y,left,top,width,height,outline,solid]])=>{
  const transform=`translate(${x*scale} ${y*scale}) scale(${scale})`;
  const rule=['mail','package'].includes(id)?'evenodd':'nonzero';
  geometry[id]={cx:(left+width/2)*scale,top:top*scale,bottom:(top+height)*scale,half:width*scale/2};
  return `<path id="ph-${id}" transform="${transform}" d="${outline}"/>
    <path id="solid-${id}" transform="${transform}" fill-rule="${rule}" clip-rule="${rule}" d="${solid}"/>
    <clipPath id="bowl-${id}"><use href="#solid-${id}"/></clipPath>`;
});
byId('art').insertAdjacentHTML('beforeend',definitions.join(''));
geometry.coffee.cx=22.5;
function emblem(mark,cls='emblem'){
  return `<svg class="${cls}" viewBox="0 0 48 48" aria-hidden="true"><use href="#ph-${mark}" fill="currentColor" stroke="none"/></svg>`;
}
function bowlGlyph(key, detailed=true){
  if(!detailed)return `<svg viewBox="0 0 48 48" aria-hidden="true" class="bowl"><use class="outline" href="#ph-${key}"/></svg>`;
  return `<svg viewBox="0 0 48 48" aria-hidden="true" class="bowl">
    <g class="object">
      <use class="outline" href="#ph-${key}"/>
      <use class="solid" href="#solid-${key}"/>
      <g clip-path="url(#bowl-${key})" class="mask"></g>
      <g class="badge">
        <circle cx="37.5" cy="37.5" r="10.6"/>
        <path class="tick" pathLength="1" d="M32.4 37.4 36 41 42.6 34.2"/>
      </g>
    </g>
  </svg>`;
}
function symbolFor(item){
  return item.art&&item.art!=='none'?item.art:'plain';
}
function completionButton(item,done=false){
  const key=symbolFor(item);
  const action=done?'restore':'complete';
  const label=escapeText((done?'Вернуть в работу «':'Завершить «')+item.title+'»');
  return `<button type="button" class="seal" data-do="${action}" data-symbol="${key}" title="${label}" aria-label="${label}">${bowlGlyph(key,done)}</button>`;
}
function miniature(mark){
  return mark&&mark!=='none'?emblem(mark):'';
}
export function artButton(id,selected){
  const name=emblems[id];
  return `<button type="button" data-do="choose-art" data-art="${id}" aria-label="${name}" title="${name}" aria-pressed="${selected===id}">${emblem(id)}</button>`;
}

export function quickIcons(selected){
  const keys=selected!=='none' && Object.hasOwn(emblems,selected) && !shortcuts.includes(selected)
    ? [selected,...shortcuts.slice(0,-1)] : shortcuts;
  return keys.map(key=>artButton(key,selected)).join('');
}

function picker(card){
  return `<div class="icon-title"><h3>Значок задачи</h3><button data-do="choose-art" data-art="none" aria-pressed="${card.art==='none'}">${emblem('none')}${labelText('Без значка')}</button></div>
    <div class="palette" role="group" aria-label="Быстрый выбор">${quickIcons(card.art)}</div>
    <button class="more-icons" data-do="icons" aria-haspopup="dialog">${icon('grid')}${labelText('Все значки')}<span class="digits">${iconNames.length-1}</span>${icon('right')}</button>`;
}
function heroPrint(){
  return `<div class="vignette" aria-hidden="true">
    <svg class="topo" viewBox="0 0 212 190"><use href="#map-lines"/></svg>
    <i class="disc-back"></i>
  </div>`;
}
function etching(){
  const lines=Array.from({length:34},(_,i)=>{
    const y=20+4.4*i;
    return `<path d="M-5 ${y+40}Q30 ${y+20} 34 ${y+54-1.6*i}T90 ${y+14+Math.sin(i/6)*10}C142 ${y-32} 161 ${y+3} 224 ${y-70}"/>`;
  }).join('');
  return `<symbol id="map-lines" viewBox="0 0 212 190"><g stroke="currentColor" stroke-width=".79">${lines}</g></symbol>`;
}
byId('art').insertAdjacentHTML('beforeend',etching());
const papers={fjord:'Фьорд',taiga:'Тайга',aurora:'Сияние',mist:'Туман',dunes:'Дюны',graphite:'Графит'};
function northernPrints(){
  let seed=42761;
  const random=()=>((seed=(1664525*seed+1013904223)>>>0)/4294967296);
  const n=x=>Math.round(x*10)/10;
  const path=(coords,color,opacity=1)=>`<path d="${coords}" fill="${color}" opacity="${opacity}"/>`;
  const disk=(x,y,r,color,opacity=1)=>`<circle cx="${x}" cy="${y}" r="${r}" fill="${color}" opacity="${opacity}"/>`;
  const rect=(y,h,fill)=>`<rect y="${y}" width="400" height="${h}" fill="${fill}"/>`;
  const vertical=(key,colors)=>`<linearGradient id="${key}" x2="0" y2="1">${colors.map((c,i)=>`<stop offset="${i/(colors.length-1)}" stop-color="${c}"/>`).join('')}</linearGradient>`;
  const glow=(key,color)=>`<radialGradient id="${key}"><stop stop-color="${color}" stop-opacity=".85"/><stop offset="1" stop-color="${color}" stop-opacity="0"/></radialGradient>`;
  function ridge(points,color,bottom,rough=3,snow=0){
    let shape='',lit='',shade='';
    for(let i=1;i<points.length;i++){
      const [x0,y0]=points[i-1],[x1,y1]=points[i];
      let noise=0;
      for(let x=x0;x<x1;x++){
        const f=(x-x0)/(x1-x0);
        noise=noise*.8+(random()-.5)*rough;
        const y=n(y0+(y1-y0)*f+noise*Math.min(1,f*4,(1-f)*4));
        shape+=`${shape?'L':'M'}${x} ${y}`;
        if(!snow||y>snow||random()>.72)continue;
        const l=(snow-y)*(.21+.74*random()),sign=y1>y0?1:-1;
        const stripe=`M${x} ${y}l${n(sign*l*.15)} ${n(l*.51)} ${n(-sign*l*.08)} ${n(l*.06)} ${n(sign*l*.34)} ${n(l*.6)}L${x+2} ${y}z`;
        if(y1>y0||random()<.26)lit+=stripe;
        else shade+=stripe;
      }
    }
    return path(shape+`L400 ${bottom}H0Z`,color)+(lit?path(lit,'#e1e9e4',.66)+path(shade,'#24353f',.36):'');
  }
  function wood(Y,slope,lift,branches,color,base){
    let trunks='',hill='';
    for(let x=-3;x<=405;x+=2){
      const y=n(Y+slope*x+Math.sin(x*.024+lift*.07)*lift+Math.sin(x*.073)*lift*.21);
      const h=(.17+.86*random())*branches,w=h*.136;
      hill+=`L${x} ${y}`;
      if(random()<.18)continue;
      trunks+=`M${x} ${n(y-h)}l${n(w*.54)} ${n(h*.54)}h${n(-w*.26)}l${n(w*.53)} ${n(h*.24)}h${n(-w*.3)}L${n(x+w)} ${y+2}H${n(x-w)}L${n(x-w*.5)} ${n(y-.22*h)}h${n(-w*.26)}l${n(w*.49)} ${n(-h*.25)}h${n(-w*.24)}Z`;
    }
    return path(`M-3 ${base}${hill}L405 ${base}Z${trunks}`,color);
  }
  function skyDots(count){
    let stars='';
    for(let i=0;i<count;i++)stars+=disk(n(random()*400),n(random()*155),n(.22+random()**3*.9),'#f8f2d9',n(.2+random()*.7));
    return stars;
  }
  function water(top,xSun,glint){
    let patches='',streaks='';
    for(let i=0;i<420;i++){
      const depth=random()**2;
      const length=n(random()*(depth*60+22)+1),x=n(random()*440-24),y=n(top+depth*325);
      patches+=`M${x} ${y}h${length}l${n(-length*.87)} ${n(.2+depth*.75)}z`;
      if(i<96)streaks+=`M${n(xSun+(random()-.5)*(28+depth*85)-length/2)} ${y}h${length}l${n(-length*.74)} ${n(.35+.5*random())}z`;
    }
    return path(patches,'#d7e5df',.24)+path(streaks,glint,.75);
  }
  const crags=[[0,116],[25,88],[39,103],[62,84],[77,95],[97,72],[104,76],[112,88],[121,86],[141,112],[151,107],[183,142],[216,160],[285,139],[308,110],[319,116],[342,94],[352,102],[370,75],[400,108]];
  const distance=[[0,84],[64,116],[100,91],[119,101],[145,87],[175,128],[193,109],[201,116],[211,112],[224,129],[238,120],[251,131],[281,115],[297,125],[344,103],[383,72],[400,106]];
  const birds=`<path d="M167 90q4-1 6 3 2-4 6-4m-20 11q3 0 4 2 1-3 4-3m18-15q2 0 3 2 1-3 4-3" stroke="#1b3035" stroke-width="1" fill="none" opacity=".8"/>`;
  let defs=vertical('fjord-sky',['#203743','#748b97','#c1ccca','#fbdcb1'])+vertical('mountain',['#465960','#839797'])+
    vertical('fjord-water',['#e8c99e','#728d93','#3f595f','#243d45','#192c35','#172228'])+glow('peach','#ffb973')+
    vertical('taiga-sky',['#132b2c','#809790','#e5e3cc','#bccdbf','#556d61','#142a28'])+
    vertical('fog',['#668177','#bac7b8'])+vertical('first-wood',['#233f3b','#8b9b8e'])+
    vertical('polar-sky',['#071722','#173545','#326568','#8aa39b'])+
    vertical('polar-water',['#59928c','#264450','#142737','#101a25'])+glow('halo','#9dfcca')+
    `<linearGradient id="lights" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0" stop-color="#8199ed" stop-opacity="0"/>
      <stop offset=".57" stop-color="#52f2d2" stop-opacity=".23"/>
      <stop offset=".94" stop-color="#8efac1" stop-opacity=".8"/>
      <stop offset="1" stop-color="#ceffba" stop-opacity=".12"/>
    </linearGradient>`;
  const scene=(key,body)=>`<g id="bg-${key}" stroke="none">${body}</g>`;
  const fjord=rect(0,175,'url(#fjord-sky)')+disk(255,117,129,'url(#peach)',.59)+disk(255,117,24,'#ffb074')+
    path('M82 95h106l-18 1.4zm127 12h114l-69 1.8-29-.6zm25 5h47l-22 .9zm80-24h86v1.5z','#f8e9d8',.55)+birds+
    ridge(distance,'#9babb0',167,2,114)+ridge(crags,'url(#mountain)',168,3.8,130)+
    ridge([[0,109],[42,122],[73,140],[99,128],[145,153],[201,165],[278,152],[368,117],[400,129]],'#506970',167,2)+
    rect(166,654,'url(#fjord-water)')+water(166,255,'#ffdcac')+
    path('M0 94 40 127 63 129 108 157 157 168 174 172 130 174 0 171Z M400 118 360 134 335 153 276 165 294 169 400 171Z','#344e54')+
    path('M0 134 20 154 66 165 119 181 116 182 14 183 0 184Z M400 133 353 172 300 183 347 184 331 188 400 189Z','#20393e')+
    wood(154,.54,9,23,'#112931',530)+wood(405,-.61,7,28,'#192e33',537)+rect(515,305,'#192b30');
  const taiga=rect(0,392,'url(#taiga-sky)')+rect(392,428,'#142a28')+
    disk(128,115,98,'url(#peach)',.25)+disk(128,115,29,'#f9efd6')+birds+
    ridge([[0,114],[49,121],[132,161],[191,142],[221,147],[274,118],[310,108],[400,140]],'#91a8a2',206,1.3)+
    wood(115,.17,16,12,'url(#fog)',245)+wood(191,-.15,10,19,'url(#first-wood)',286)+
    wood(132,.33,13,39,'#36534c',340)+wood(285,-.39,12,43,'#253f3b',450)+
    wood(163,.69,22,63,'#1c3734',560)+wood(471,-.78,13,72,'#172e2b',622)+
    wood(284,.45,29,116,'#0e2423',820);
  let curtains='';
  for(let i=0;i<3;i++){
    let streaks='';
    for(let x=-52;x<451;x+=1){
      const y=95+Math.sin((x+i*61)*.021)*21+Math.sin(x*.051+i)*10+i*15;
      const h=(62+Math.sin(x*.07+i)*18+random()*25);
      streaks+=`M${x} ${n(y)}l${n(h*.32)} ${n(-h)}h${n(random()*1.7+.3)}Z`;
    }
    curtains+=path(streaks,'url(#lights)',[.85,.56,.27][i]);
  }
  const aurora=rect(0,177,'url(#polar-sky)')+disk(259,95,134,'url(#halo)',.25)+skyDots(106)+curtains+
    ridge(distance,'#345367',167,1.9,126)+ridge([[0,98],[41,118],[65,96],[139,148],[165,137],[218,161],[263,137],[284,147],[312,105],[327,115],[341,109],[377,130],[400,123]],'#172e3e',167,2.4,147)+
    rect(167,653,'url(#polar-water)')+water(167,166,'#82dac5')+wood(137,.47,10,23,'#102533',530)+
    wood(355,-.5,13,34,'#0c202a',580)+rect(523,297,'#0c202a');
  defs+=vertical('mist-sky',['#202226','#85898c','#dddcd8','#a2a3a2'])+
    vertical('mist-cliff',['#606369','#babcbc'])+vertical('mist-lake',['#bbbdbf','#707375','#323439'])+
    vertical('dunes-sky',['#372f2e','#a59180','#f0dabb','#e0c3a1'])+
    vertical('dunes-near',['#93745e','#504037','#272322'])+glow('sand-glow','#ffe7ca');
  const mist=rect(0,820,'#1d1e20')+rect(0,182,'url(#mist-sky)')+
    disk(162,106,28,'#eeefeb',.87)+ridge(distance,'#97999c',169,1.8)+
    ridge(crags,'url(#mist-cliff)',172,2.4,116)+
    path('M0 121Q130 109 211 135T400 121V154H0Z','#eae9e5',.26)+
    rect(160,206,'url(#mist-lake)')+water(160,162,'#faf9f0')+
    wood(119,.32,10,26,'#343638',367)+wood(270,-.39,8,21,'#282a2d',396)+birds;
  const dunes=rect(0,820,'#272322')+rect(0,207,'url(#dunes-sky)')+
    disk(261,113,102,'url(#sand-glow)',.65)+disk(261,113,25,'#fff1d2')+
    path('M0 122C56 88 126 141 194 129S320 99 400 123V208H0Z','#bea48c')+
    path('M0 140Q82 133 145 113Q223 112 308 157L400 170V225H0Z','#e2c7a6')+
    path('M145 113C127 127 167 130 136 153L0 180V140Q82 133 145 113Z','#927968')+
    path('M0 146Q83 169 190 152T342 114Q377 109 400 116V222H0Z','#b09073')+
    path('M108 159C222 141 290 137 342 114Q301 135 322 166L189 193Z','#d4b692')+
    path('M0 132C121 128 181 197 303 159Q363 141 400 147V440H0Z','url(#dunes-near)')+
    path('M0 132C100 139 111 191 202 201L0 238Z','#4a3831',.59)+birds;
  return defs+scene('fjord',fjord)+scene('taiga',taiga)+scene('aurora',aurora)+
    scene('mist',mist)+scene('dunes',dunes)+scene('graphite',rect(0,820,'#181a1d'));
}
byId('art').insertAdjacentHTML('beforeend',northernPrints());
function northArt(key,preview=false){
  return `<svg class="${preview?'swatch':'scenery'}" aria-hidden="true" viewBox="0 0 400 ${preview?254:820}" preserveAspectRatio="xMidY${preview?'Mid':'Min'} slice"><use href="#bg-${key}"/></svg>`;
}
export {geometry, emblems, emblem, bowlGlyph, symbolFor, miniature, picker, heroPrint, completionButton, papers, northArt, drawArt};
