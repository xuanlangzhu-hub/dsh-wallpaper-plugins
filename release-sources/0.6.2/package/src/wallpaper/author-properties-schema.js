// Host-side projection of author metadata and supported Wallpaper Engine controls.
import {createHash} from 'node:crypto';
import {isSceneId} from '../appearance-contract.js';
import {AUTHOR_LIMITS,AUTHOR_SCHEMA_VERSION,isAuthorObject,isAuthorKey,safeAuthorString,validateAuthorValue,authorError} from './author-properties-contract.js';

const schemeColorToken = 'ui_browse_properties_scheme_color';

// Value and label pairs from Wallpaper Engine 2.8.868.
const imageFilters = [
  ["", "无", "None"],
  ["k23_b", "生动对比", "Vibrant Contrast"],
  ["lutx32_adventure", "暗夜虹彩", "Vibrant Darkness"],
  ["lutx32_coloration", "色彩增强", "Color Boost"],
  ["simple_film", "阴影增强", "Shadow Boost"],
  ["lutx32_bluenavy", "月光", "Moon Light"],
  ["80s_post-apocalyptic_action", "深夜", "Late Night"],
  ["desert_4", "沙漠", "Desert"],
  ["desperado", "正午阳光", "Midday Sun"],
  ["lutx32_dusk", "日出", "Sunrise"],
  ["lutx32_honeyb", "蜂蜜", "Honey"],
  ["lutx32_sandyskyd", "秋天", "Autumn"],
  ["lutx32_slate", "现代深褐色", "Sepia Modern"],
  ["lutx32_westernf", "西部", "Western"],
  ["setting_sun", "日落", "Sunset"],
  ["tower", "炫色崩裂", "Color Crush"],
  ["lutx32_amber", "琥珀", "Amber"],
  ["aliens_2", "毒绿色", "Toxic Green"],
  ["lutx32_daisy", "菊花", "Daisy"],
  ["lutx32_emeraldd", "翡翠", "Emerald"],
  ["lutx32_ferne", "阴天", "Overcast"],
  ["lutx32_backsea", "蓝移", "Blueshift"],
  ["lutx32_beach", "海滩", "Beach"],
  ["lutx32_studio", "工作室照明", "Studio Lighting"],
  ["sharp_wasteland", "荒原", "Wasteland"],
  ["gamebob_2", "复古掌机", "Retro Handheld"],
];

function scenePlaybackFields(properties, locale, supportsAudioProcessing) {
  const english = locale === 'en-us';
  const options = rows => rows.map(([value, chinese, englishLabel]) => ({
    value, label:english?englishLabel:chinese,
  }));
  const controls = [
    {key:'volume', type:'slider', label:english?'Volume (%)':'音量（%）',
      defaultValue:100, min:0, max:100, step:1, fraction:false},
    {key:'rate', type:'slider', label:english?'Playback speed (%)':'播放速度（%）',
      defaultValue:100, min:10, max:200, step:1, fraction:false},
    {key:'alignment', type:'combo', label:english?'Alignment':'对齐方式', defaultValue:0,
      options:options([[0,'覆盖','Cover'],[1,'填充','Fill'],[2,'拉伸','Stretch'],[3,'居中','Center']])},
    {key:'alignmentfliph', type:'bool', label:english?'Flip horizontally':'水平翻转', defaultValue:false},
    {key:'wcc_v', type:'combo', label:english?'Image Filter':'图片筛选器', defaultValue:'',
      options:options(imageFilters)},
  ];
  if (supportsAudioProcessing === true) {
    controls.unshift({
      key:'audioprocessing', type:'bool', label:english?'Audio response':'音频监听', defaultValue:true,
    });
  }
  if (!Object.hasOwn(properties, 'wec_e')) {
    controls.push({key:'wec_e', type:'bool', label:english?'Show color options':'显示颜色选项', defaultValue:false});
    for (const [key, chinese, englishLabel] of [
      ['wec_brs','亮度','Brightness'],
      ['wec_con','对比度','Contrast'],
      ['wec_sa','饱和度','Saturation'],
      ['wec_hue','色调偏移','Hue shift'],
    ]) {
      controls.push({key, type:'slider', label:english?englishLabel:chinese,
        defaultValue:50, min:0, max:100, step:1, fraction:false});
    }
  }
  return controls.filter(field => !Object.hasOwn(properties, field.key))
    .map((field, order) => ({...field, order, supported:true, reason:null, engineSetting:true}));
}

function label(value,fallback,localization,locale){
  let text=typeof value==='string'?value:fallback;
  if(text.startsWith('ui_'))for(const lang of [...new Set([locale,'zh-chs','en-us'])]){const table=localization?.[lang];if(isAuthorObject(table)&&Object.hasOwn(table,text)&&typeof table[text]==='string'){text=table[text];break;}}
  return text.slice(0,AUTHOR_LIMITS.label*4).replace(/<[^>]*>/g,'').replace(/[<>\x00-\x1f\x7f]/g,' ').slice(0,AUTHOR_LIMITS.label).trim()||fallback;
}

export function createAuthorSchema(metadata,{locale='zh-chs'}={}){
  if(!isSceneId(metadata?.wallpaperId)||!['scene','web'].includes(metadata.type)||!['Everyone','Questionable','Mature'].includes(metadata.contentRating))throw authorError('author_metadata_invalid');
  if(!['zh-chs','en-us'].includes(locale))throw authorError('author_locale_invalid');
  const raw=metadata.properties;if(raw!==null&&raw!==undefined&&!isAuthorObject(raw))throw authorError('author_schema_invalid');
  const entries=Object.entries(raw??{});if(entries.length>AUTHOR_LIMITS.declaredFields)throw authorError('author_schema_limit');
  const fields=[];let omittedInvalidKeys=0;
  for(const [key,input]of entries){
    if(!isAuthorKey(key)){omittedInvalidKeys++;continue;}
    const value=isAuthorObject(input)?input:{},type=typeof value.type==='string'&&value.type.length<=24?value.type:'unknown';
    const field={key,type,label:label(value.text,key,metadata.localization,locale),order:Number.isFinite(value.order)?Math.max(-1e6,Math.min(1e6,value.order)):fields.length,supported:false,reason:'unsupported-type'};
    if(key==='schemecolor'&&type==='color'&&value.text===schemeColorToken){
      if(field.label===schemeColorToken)field.label=locale==='en-us'?'Scheme color':'主题配色';
      if(metadata.type==='scene')field.engineSetting=true;
    }
    if(Object.hasOwn(value,'condition')&&value.condition!==null&&value.condition!==undefined&&value.condition!==''){field.reason='unsupported-condition';fields.push(field);continue;}
    try{
      if(!['bool','slider','color','combo','textinput'].includes(type)){fields.push(field);continue;}
      if(type==='slider'){
        if(!Number.isFinite(value.min)||!Number.isFinite(value.max)||Math.abs(value.min)>AUTHOR_LIMITS.number||Math.abs(value.max)>AUTHOR_LIMITS.number||value.max<value.min||value.fraction!==undefined&&typeof value.fraction!=='boolean')throw authorError('slider-invalid');
        field.min=value.min;field.max=value.max;field.fraction=value.fraction===true;field.step=value.step===undefined?null:value.step;
        if(field.step!==null&&(!Number.isFinite(field.step)||field.step<=0||field.step>AUTHOR_LIMITS.number))throw authorError('slider-invalid');
      }
      if(type==='combo'){
        if(!Array.isArray(value.options)||!value.options.length||value.options.length>AUTHOR_LIMITS.options)throw authorError('combo-invalid');
        const seen=new Set();field.options=value.options.map((option,index)=>{if(!isAuthorObject(option)||!['string','boolean','number'].includes(typeof option.value)||typeof option.value==='number'&&(!Number.isFinite(option.value)||Math.abs(option.value)>AUTHOR_LIMITS.number))throw authorError('combo-invalid');if(typeof option.value==='string')safeAuthorString(option.value,128);const identity=JSON.stringify(option.value);if(seen.has(identity))throw authorError('combo-invalid');seen.add(identity);return{label:label(option.label,String(index+1),metadata.localization,locale),value:option.value};});
      }
      field.supported=true;field.defaultValue=validateAuthorValue(field,value.value);field.reason=null;
    }catch{field.supported=false;field.reason='invalid-declaration';delete field.defaultValue;delete field.options;delete field.min;delete field.max;delete field.step;delete field.fraction;}
    fields.push(field);
  }
  fields.sort((a,b)=>a.order-b.order||a.key.localeCompare(b.key,'en'));
  if(metadata.type==='scene')fields.unshift(...scenePlaybackFields(raw??{},locale,metadata.supportsAudioProcessing));
  const schema={schemaVersion:AUTHOR_SCHEMA_VERSION,wallpaperId:metadata.wallpaperId,type:metadata.type,contentRating:metadata.contentRating,defaultsOnly:true,currentValuesKnown:false,state:fields.some(f=>f.supported)?'ready':entries.length===0?'empty':'unsupported',fields,omittedInvalidKeys};
  const fingerprint=createHash('sha256').update(JSON.stringify(schema)).digest('hex');return{...schema,fingerprint};
}
