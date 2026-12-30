const byId=id=>document.getElementById(id);
const symbols={
  brand:'<path d="M1 22 13 2l3.1 5.2L7.2 22H1Zm9.7 0 9-15 9 15h-6.1l-2.9-4.9-3 4.9h-6Z" fill="currentColor" stroke="none"/>',
  close:'<path d="M5 5l14 14m0-14L5 19"/>',
  pin:'<path d="m14.5 3 6.5 6.5m-8.5 6.4-5.8 5.8m8.8-17.5-6 4.4-4.7.7 9.9 9.9.7-4.7 4.4-6"/>',
  check:'<path d="m3 12 6 6 12-12"/>',
  grip:'<g fill="currentColor" stroke="none">'+[5,12,19].flatMap(y=>[9,15].map(x=>'<circle cx="'+x+'" cy="'+y+'" r="1.48"/>')).join('')+'</g>',
  plus:'<path d="M12 4v16M4 12h16"/>',
  history:'<path d="M3 4v5h5m-4.6-.6a9 9 0 1 1-.2 6.4M12 7v5l3 2"/>',
  right:'<path d="M4 12h16m-6-6 6 6-6 6"/>',
  account:'<circle cx="12" cy="8" r="3.5"/><path d="M4.5 21a7.5 7.5 0 0 1 15 0"/>',
  picture:'<rect x="3" y="4" width="18" height="16" rx="3"/><circle cx="8.5" cy="9" r="1.5"/><path d="m4 18 5-5 3 3 4.5-6 4.5 6"/>',
  last:'<path d="M5 20h14M12 4v12m-5.5-5.5L12 16l5.5-5.5"/>',
  retry:'<path d="M4.6 9a7.9 7.9 0 0 1 13-3L20 8.5M20 4v5h-5m4.4 6a7.9 7.9 0 0 1-13 3L4 15.5M4 20v-5h5"/>',
  restore:'<path d="M3 10h12a6 6 0 1 1 0 12h-2M9 4l-6 6 6 6"/>',
  back:'<path d="m10 5-7 7 7 7M3 12h17"/>',
};
const icon=(id,cls='')=>`<svg viewBox="0 0 ${id==='brand'?'30 24':'24 24'}" aria-hidden="true" class="${cls}">${symbols[id]}</svg>`;
const miniBrand=`<span class="brand">${icon('brand')}</span>`;
const escapeText=value=>String(value).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const labelText=value=>`<span class="ink">${escapeText(value)}</span>`;
const two=n=>String(n).padStart(2,'0');
const glyph=(action,symbol,label,cls='icon',flags='')=>`<button type="button" class="${cls}" data-do="${action}" title="${escapeText(label)}" aria-label="${escapeText(label)}" ${flags}>${icon(symbol)}</button>`;
export {icon, miniBrand, labelText, glyph, escapeText, two};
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
// Phosphor Icons Core 2.1.1, Regular and Fill. The filled envelope and parcel
// retain their outside silhouettes and use custom negative space for the seams.
// See licenses/Phosphor.txt.
const marks={
 "document":[
  "M213.66,82.34l-56-56A8,8,0,0,0,152,24H56A16,16,0,0,0,40,40V216a16,16,0,0,0,16,16H200a16,16,0,0,0,16-16V88A8,8,0,0,0,213.66,82.34ZM160,51.31,188.69,80H160ZM200,216H56V40h88V88a8,8,0,0,0,8,8h48V216Zm-32-80a8,8,0,0,1-8,8H96a8,8,0,0,1,0-16h64A8,8,0,0,1,168,136Zm0,32a8,8,0,0,1-8,8H96a8,8,0,0,1,0-16h64A8,8,0,0,1,168,168Z",
  "M213.66,82.34l-56-56A8,8,0,0,0,152,24H56A16,16,0,0,0,40,40V216a16,16,0,0,0,16,16H200a16,16,0,0,0,16-16V88A8,8,0,0,0,213.66,82.34ZM160,176H96a8,8,0,0,1,0-16h64a8,8,0,0,1,0,16Zm0-32H96a8,8,0,0,1,0-16h64a8,8,0,0,1,0,16Zm-8-56V44l44,44Z"
 ],
 "camera":[
  "M208,56H180.28L166.65,35.56A8,8,0,0,0,160,32H96a8,8,0,0,0-6.65,3.56L75.71,56H48A24,24,0,0,0,24,80V192a24,24,0,0,0,24,24H208a24,24,0,0,0,24-24V80A24,24,0,0,0,208,56Zm8,136a8,8,0,0,1-8,8H48a8,8,0,0,1-8-8V80a8,8,0,0,1,8-8H80a8,8,0,0,0,6.66-3.56L100.28,48h55.43l13.63,20.44A8,8,0,0,0,176,72h32a8,8,0,0,1,8,8ZM128,88a44,44,0,1,0,44,44A44.05,44.05,0,0,0,128,88Zm0,72a28,28,0,1,1,28-28A28,28,0,0,1,128,160Z",
  "M208,56H180.28L166.65,35.56A8,8,0,0,0,160,32H96a8,8,0,0,0-6.65,3.56L75.71,56H48A24,24,0,0,0,24,80V192a24,24,0,0,0,24,24H208a24,24,0,0,0,24-24V80A24,24,0,0,0,208,56Zm-44,76a36,36,0,1,1-36-36A36,36,0,0,1,164,132Z"
 ],
 "package":[
  "M223.68,66.15,135.68,18a15.88,15.88,0,0,0-15.36,0l-88,48.17a16,16,0,0,0-8.32,14v95.64a16,16,0,0,0,8.32,14l88,48.17a15.88,15.88,0,0,0,15.36,0l88-48.17a16,16,0,0,0,8.32-14V80.18A16,16,0,0,0,223.68,66.15ZM128,32l80.34,44-29.77,16.3-80.35-44ZM128,120,47.66,76l33.9-18.56,80.34,44ZM40,90l80,43.78v85.79L40,175.82Zm176,85.78h0l-80,43.79V133.82l32-17.51V152a8,8,0,0,0,16,0V107.55L216,90v85.77Z",
  "M223.68,66.15,135.68,18a15.88,15.88,0,0,0-15.36,0l-88,48.17a16,16,0,0,0-8.32,14v95.64a16,16,0,0,0,8.32,14l88,48.17a15.88,15.88,0,0,0,15.36,0l88-48.17a16,16,0,0,0,8.32-14V80.18A16,16,0,0,0,223.68,66.15ZM48 89a7 7 0 0 1 6.72-12.28L128 116.9 160.7 99 90.5 60.6a7 7 0 0 1 6.72-12.28L175 91.2 201.28 76.72a7 7 0 0 1 6.72 12.28L182 103.2V148a7 7 0 0 1-14 0V110.85L135 129V205a7 7 0 0 1-14 0V129Z"
 ],
 "coffee":[
  "M80,56V24a8,8,0,0,1,16,0V56a8,8,0,0,1-16,0Zm40,8a8,8,0,0,0,8-8V24a8,8,0,0,0-16,0V56A8,8,0,0,0,120,64Zm32,0a8,8,0,0,0,8-8V24a8,8,0,0,0-16,0V56A8,8,0,0,0,152,64Zm96,56v8a40,40,0,0,1-37.51,39.91,96.59,96.59,0,0,1-27,40.09H208a8,8,0,0,1,0,16H32a8,8,0,0,1,0-16H56.54A96.3,96.3,0,0,1,24,136V88a8,8,0,0,1,8-8H208A40,40,0,0,1,248,120ZM200,96H40v40a80.27,80.27,0,0,0,45.12,72h69.76A80.27,80.27,0,0,0,200,136Zm32,24a24,24,0,0,0-16-22.62V136a95.78,95.78,0,0,1-1.2,15A24,24,0,0,0,232,128Z",
  "M208,80H32a8,8,0,0,0-8,8v48a96.3,96.3,0,0,0,32.54,72H32a8,8,0,0,0,0,16H208a8,8,0,0,0,0-16H183.46a96.59,96.59,0,0,0,27-40.09A40,40,0,0,0,248,128v-8A40,40,0,0,0,208,80Zm24,48a24,24,0,0,1-17.2,23,95.78,95.78,0,0,0,1.2-15V97.38A24,24,0,0,1,232,120ZM112,56V24a8,8,0,0,1,16,0V56a8,8,0,0,1-16,0Zm32,0V24a8,8,0,0,1,16,0V56a8,8,0,0,1-16,0ZM80,56V24a8,8,0,0,1,16,0V56a8,8,0,0,1-16,0Z"
 ],
 "light":[
  "M176,232a8,8,0,0,1-8,8H88a8,8,0,0,1,0-16h80A8,8,0,0,1,176,232Zm40-128a87.55,87.55,0,0,1-33.64,69.21A16.24,16.24,0,0,0,176,186v6a16,16,0,0,1-16,16H96a16,16,0,0,1-16-16v-6a16,16,0,0,0-6.23-12.66A87.59,87.59,0,0,1,40,104.49C39.74,56.83,78.26,17.14,125.88,16A88,88,0,0,1,216,104Zm-16,0a72,72,0,0,0-73.74-72c-39,.92-70.47,33.39-70.26,72.39a71.65,71.65,0,0,0,27.64,56.3A32,32,0,0,1,96,186v6h64v-6a32.15,32.15,0,0,1,12.47-25.35A71.65,71.65,0,0,0,200,104Zm-16.11-9.34a57.6,57.6,0,0,0-46.56-46.55,8,8,0,0,0-2.66,15.78c16.57,2.79,30.63,16.85,33.44,33.45A8,8,0,0,0,176,104a9,9,0,0,0,1.35-.11A8,8,0,0,0,183.89,94.66Z",
  "M176,232a8,8,0,0,1-8,8H88a8,8,0,0,1,0-16h80A8,8,0,0,1,176,232Zm40-128a87.55,87.55,0,0,1-33.64,69.21A16.24,16.24,0,0,0,176,186v6a16,16,0,0,1-16,16H96a16,16,0,0,1-16-16v-6a16,16,0,0,0-6.23-12.66A87.59,87.59,0,0,1,40,104.49C39.74,56.83,78.26,17.14,125.88,16A88,88,0,0,1,216,104Zm-32.11-9.34a57.6,57.6,0,0,0-46.56-46.55,8,8,0,0,0-2.66,15.78c16.57,2.79,30.63,16.85,33.44,33.45A8,8,0,0,0,176,104a9,9,0,0,0,1.35-.11A8,8,0,0,0,183.89,94.66Z"
 ],
 "auto":[
  "M240,104H229.2L201.42,41.5A16,16,0,0,0,186.8,32H69.2a16,16,0,0,0-14.62,9.5L26.8,104H16a8,8,0,0,0,0,16h8v80a16,16,0,0,0,16,16H64a16,16,0,0,0,16-16V184h96v16a16,16,0,0,0,16,16h24a16,16,0,0,0,16-16V120h8a8,8,0,0,0,0-16ZM69.2,48H186.8l24.89,56H44.31ZM64,200H40V184H64Zm128,0V184h24v16Zm24-32H40V120H216ZM56,144a8,8,0,0,1,8-8H80a8,8,0,0,1,0,16H64A8,8,0,0,1,56,144Zm112,0a8,8,0,0,1,8-8h16a8,8,0,0,1,0,16H176A8,8,0,0,1,168,144Z",
  "M240,104H229.2L201.42,41.5A16,16,0,0,0,186.8,32H69.2a16,16,0,0,0-14.62,9.5L26.8,104H16a8,8,0,0,0,0,16h8v80a16,16,0,0,0,16,16H64a16,16,0,0,0,16-16v-8h96v8a16,16,0,0,0,16,16h24a16,16,0,0,0,16-16V120h8a8,8,0,0,0,0-16ZM80,152H56a8,8,0,0,1,0-16H80a8,8,0,0,1,0,16Zm120,0H176a8,8,0,0,1,0-16h24a8,8,0,0,1,0,16ZM44.31,104,69.2,48H186.8l24.89,56Z"
 ],
 "mail":[
  "M224,48H32a8,8,0,0,0-8,8V192a16,16,0,0,0,16,16H216a16,16,0,0,0,16-16V56A8,8,0,0,0,224,48Zm-96,85.15L52.57,64H203.43ZM98.71,128,40,181.81V74.19Zm11.84,10.85,12,11.05a8,8,0,0,0,10.82,0l12-11.05,58,53.15H52.57ZM157.29,128,216,74.18V181.82Z",
  "M224,48H32a8,8,0,0,0-8,8V192a16,16,0,0,0,16,16H216a16,16,0,0,0,16-16V56A8,8,0,0,0,224,48ZM44 78a7.4 7.4 0 0 1 10-11L128 134.8 202 67a7.4 7.4 0 0 1 10 11L133 150.4q-5 5-10 0Z"
 ],
 "house":[
  "M219.31,108.68l-80-80a16,16,0,0,0-22.62,0l-80,80A15.87,15.87,0,0,0,32,120v96a8,8,0,0,0,8,8h64a8,8,0,0,0,8-8V160h32v56a8,8,0,0,0,8,8h64a8,8,0,0,0,8-8V120A15.87,15.87,0,0,0,219.31,108.68ZM208,208H160V152a8,8,0,0,0-8-8H104a8,8,0,0,0-8,8v56H48V120l80-80,80,80Z",
  "M224,120v96a8,8,0,0,1-8,8H160a8,8,0,0,1-8-8V164a4,4,0,0,0-4-4H108a4,4,0,0,0-4,4v52a8,8,0,0,1-8,8H40a8,8,0,0,1-8-8V120a16,16,0,0,1,4.69-11.31l80-80a16,16,0,0,1,22.62,0l80,80A16,16,0,0,1,224,120Z"
 ],
 "tools":[
  "M226.76,69a8,8,0,0,0-12.84-2.88l-40.3,37.19-17.23-3.7-3.7-17.23,37.19-40.3A8,8,0,0,0,187,29.24,72,72,0,0,0,88,96,72.34,72.34,0,0,0,94,124.94L33.79,177c-.15.12-.29.26-.43.39a32,32,0,0,0,45.26,45.26c.13-.13.27-.28.39-.42L131.06,162A72,72,0,0,0,232,96,71.56,71.56,0,0,0,226.76,69ZM160,152a56.14,56.14,0,0,1-27.07-7,8,8,0,0,0-9.92,1.77L67.11,211.51a16,16,0,0,1-22.62-22.62L109.18,133a8,8,0,0,0,1.77-9.93,56,56,0,0,1,58.36-82.31l-31.2,33.81a8,8,0,0,0-1.94,7.1L141.83,108a8,8,0,0,0,6.14,6.14l26.35,5.66a8,8,0,0,0,7.1-1.94l33.81-31.2A56.06,56.06,0,0,1,160,152Z",
  "M232,96a72,72,0,0,1-100.94,66L79,222.22c-.12.14-.26.29-.39.42a32,32,0,0,1-45.26-45.26c.14-.13.28-.27.43-.39L94,124.94a72.07,72.07,0,0,1,83.54-98.78,8,8,0,0,1,3.93,13.19L144,80l5.66,26.35L176,112l40.65-37.52a8,8,0,0,1,13.19,3.93A72.6,72.6,0,0,1,232,96Z"
 ],
 "book":[
  "M232,48H160a40,40,0,0,0-32,16A40,40,0,0,0,96,48H24a8,8,0,0,0-8,8V200a8,8,0,0,0,8,8H96a24,24,0,0,1,24,24,8,8,0,0,0,16,0,24,24,0,0,1,24-24h72a8,8,0,0,0,8-8V56A8,8,0,0,0,232,48ZM96,192H32V64H96a24,24,0,0,1,24,24V200A39.81,39.81,0,0,0,96,192Zm128,0H160a39.81,39.81,0,0,0-24,8V88a24,24,0,0,1,24-24h64Z",
  "M240,56V200a8,8,0,0,1-8,8H160a24,24,0,0,0-24,23.94,7.9,7.9,0,0,1-5.12,7.55A8,8,0,0,1,120,232a24,24,0,0,0-24-24H24a8,8,0,0,1-8-8V56a8,8,0,0,1,8-8H88a32,32,0,0,1,32,32v87.73a8.17,8.17,0,0,0,7.47,8.25,8,8,0,0,0,8.53-8V80a32,32,0,0,1,32-32h64A8,8,0,0,1,240,56Z"
 ],
 "pine":[
  "M230.32,187.09l-46-59.09H208a8,8,0,0,0,6.34-12.88l-80-104a8,8,0,0,0-12.68,0l-80,104A8,8,0,0,0,48,128H71.64l-46,59.09A8,8,0,0,0,32,200h88v40a8,8,0,0,0,16,0V200h88a8,8,0,0,0,6.32-12.91ZM48.36,184l46-59.09A8,8,0,0,0,88,112H64.25L128,29.12,191.75,112H168a8,8,0,0,0-6.31,12.91L207.64,184Z",
  "M231.19,195.51A8,8,0,0,1,224,200H136v40a8,8,0,0,1-16,0V200H32a8,8,0,0,1-6.31-12.91l46-59.09H48a8,8,0,0,1-6.34-12.88l80-104a8,8,0,0,1,12.68,0l80,104A8,8,0,0,1,208,128H184.36l45.95,59.09A8,8,0,0,1,231.19,195.51Z"
 ],
 "sail":[
  "M247.21,172.53A8,8,0,0,0,240,168H144V144h72a8,8,0,0,0,5.92-13.38L144,44.91V8a8,8,0,0,0-14.21-5l-104,128A8,8,0,0,0,32,144h96v24H16a8,8,0,0,0-6.25,13l29.6,37a15.93,15.93,0,0,0,12.49,6H204.16a15.93,15.93,0,0,0,12.49-6l29.6-37A8,8,0,0,0,247.21,172.53ZM197.92,128H144V68.69ZM48.81,128,128,30.53V128Zm155.35,80H51.84l-19.2-24H223.36Z",
  "M160,140V72.85a4,4,0,0,1,7-2.69l55,60.46a8,8,0,0,1,.43,10.26,8.24,8.24,0,0,1-6.58,3.12H164A4,4,0,0,1,160,140Zm87.21,32.53A8,8,0,0,0,240,168H144V8a8,8,0,0,0-14.21-5l-104,128A8,8,0,0,0,32,144h96v24H16a8,8,0,0,0-6.25,13l29.6,37a15.93,15.93,0,0,0,12.49,6H204.16a15.93,15.93,0,0,0,12.49-6l29.6-37A8,8,0,0,0,247.21,172.53Z"
 ],
 "plain":[
  "M128,24A104,104,0,1,0,232,128,104.11,104.11,0,0,0,128,24Zm0,192a88,88,0,1,1,88-88A88.1,88.1,0,0,1,128,216Z",
  "M232,128A104,104,0,1,1,128,24,104.13,104.13,0,0,1,232,128Z"
 ],
 "none":[
  "M128,24A104,104,0,1,0,232,128,104.11,104.11,0,0,0,128,24Zm88,104a87.56,87.56,0,0,1-20.41,56.28L71.72,60.4A88,88,0,0,1,216,128ZM40,128A87.56,87.56,0,0,1,60.41,71.72L184.28,195.6A88,88,0,0,1,40,128Z",
  "M200,128a71.69,71.69,0,0,1-15.78,44.91L83.09,71.78A71.95,71.95,0,0,1,200,128ZM56,128a71.95,71.95,0,0,0,116.91,56.22L71.78,83.09A71.69,71.69,0,0,0,56,128Zm180,0A108,108,0,1,1,128,20,108.12,108.12,0,0,1,236,128Zm-20,0a88,88,0,1,0-88,88A88.1,88.1,0,0,0,216,128Z"
 ]
};
const geometry={};
for(const [id,pair] of Object.entries(marks)){
  const [outline,solid]=pair;
  byId('art').insertAdjacentHTML('beforeend',`
    <path id="ph-${id}" d="${outline}"/>
    <path id="solid-${id}" fill-rule="${['mail','package'].includes(id)?'evenodd':'nonzero'}" clip-rule="${['mail','package'].includes(id)?'evenodd':'nonzero'}" d="${solid}"/>
    <clipPath id="bowl-${id}"><use href="#solid-${id}"/></clipPath>`);
  // Put the visible drawing at the centre of its 48px viewBox. Preserve the same
  // coordinate system for the outline, the fill mask and the liquid surface.
  const source=byId('ph-'+id),mask=byId('solid-'+id);
  const stroke=source.getBBox(),box=mask.getBBox();
  const scale=48/256;
  const dx=stroke.width?24-scale*(stroke.x+stroke.width/2):0;
  const dy=stroke.height?24-scale*(stroke.y+stroke.height/2):0;
  for(const path of [source,mask])path.setAttribute('transform',`translate(${dx} ${dy}) scale(${scale})`);
  const top=dy+box.y*scale,bottom=top+box.height*scale;
  geometry[id]=box.width>0?{cx:dx+(box.x+box.width/2)*scale,top,bottom,half:box.width*scale/2}:
    {cx:24,top:1,bottom:47,half:21};
}
geometry.coffee.cx=22.5;

// Use the very same object outlines for the picker, drag preview and completion.
const emblems={none:'Без значка',document:'Документы',camera:'Фотография',package:'Посылка',coffee:'Кофе',
  light:'Свет',auto:'Автомобиль',mail:'Письмо',house:'Дом',tools:'Инструменты',book:'Чтение',pine:'Природа',sail:'Путешествие'};
function emblem(mark,cls='emblem'){
  return `<svg class="${cls}" viewBox="0 0 48 48" aria-hidden="true"><use href="#ph-${mark}" fill="currentColor" stroke="none"/></svg>`;
}
function bowlGlyph(key){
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
  return `<button type="button" class="seal" data-do="${action}" data-symbol="${key}" title="${label}" aria-label="${label}">${bowlGlyph(key)}</button>`;
}
function miniature(mark){
  return mark&&mark!=='none'?emblem(mark):'';
}
function picker(card){
  const one=([id,name])=>`<button data-do="choose-art" data-art="${id}" aria-label="${name}" title="${name}" aria-pressed="${card.art===id}">${emblem(id)}</button>`;
  return `<div class="icon-title"><h3>Значок задачи</h3><button data-do="choose-art" data-art="none" aria-pressed="${card.art==='none'}">${emblem('none')}${labelText('Без значка')}</button></div>
    <div class="palette" role="group" aria-label="Значок задачи">${Object.entries(emblems).slice(1).map(one).join('')}</div>`;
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
const papers={fjord:'Фьорд',taiga:'Тайга',aurora:'Сияние',graphite:'Графит'};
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
  return defs+scene('fjord',fjord)+scene('taiga',taiga)+scene('aurora',aurora)+scene('graphite',rect(0,820,'#181e1e'));
}
byId('art').insertAdjacentHTML('beforeend',northernPrints());
function northArt(key,preview=false){
  return `<svg class="${preview?'swatch':'scenery'}" aria-hidden="true" viewBox="0 0 400 ${preview?254:820}" preserveAspectRatio="xMidY${preview?'Mid':'Min'} slice"><use href="#bg-${key}"/></svg>`;
}
export {geometry, emblems, emblem, bowlGlyph, symbolFor, miniature, picker, heroPrint, completionButton, papers, northArt, drawArt};
