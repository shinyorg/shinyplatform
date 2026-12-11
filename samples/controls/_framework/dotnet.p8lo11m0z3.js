//! Licensed to the .NET Foundation under one or more agreements.
//! The .NET Foundation licenses this file to you under the MIT license.

const e=()=>(async()=>{try{return new WebAssembly.Module(Uint8Array.from(atob("AGFzbQEAAAABBAFgAAADAgEAChABDgACaR9AAQMAAAsACxoL"),e=>e.codePointAt(0))),!0}catch(e){return!1}})(),o=async()=>WebAssembly.validate(new Uint8Array([0,97,115,109,1,0,0,0,1,5,1,96,0,1,123,3,2,1,0,10,15,1,13,0,65,1,253,15,65,2,253,15,253,128,2,11])),t=async()=>WebAssembly.validate(new Uint8Array([0,97,115,109,1,0,0,0,1,5,1,96,0,1,123,3,2,1,0,10,10,1,8,0,65,0,253,15,253,98,11])),n=Symbol.for("wasm promise_control");function r(e,o){let t=null;const r=new Promise(function(n,r){t={isDone:!1,promise:null,resolve:o=>{t.isDone||(t.isDone=!0,n(o),e&&e())},reject:e=>{t.isDone||(t.isDone=!0,r(e),o&&o())}}});t.promise=r;const s=r;return s[n]=t,{promise:s,promise_control:t}}function s(e){return e[n]}function i(e){e&&function(e){return void 0!==e[n]}(e)||We(!1,"Promise is not controllable")}const a="__mono_message__",l=["debug","log","trace","warn","info","error"],c="MONO_WASM: ";let d,u,f,m,g,p;function h(e){m=e}function b(e){if(ke.diagnosticTracing){const o="function"==typeof e?e():e;console.debug(c+o)}}function w(e,...o){console.info(c+e,...o)}function y(e,...o){console.info(e,...o)}function v(e,...o){console.warn(c+e,...o)}function _(e,...o){if(o&&o.length>0&&o[0]&&"object"==typeof o[0]){if(o[0].silent)return;if(o[0].toString)return void console.error(c+e,o[0].toString())}console.error(c+e,...o)}function A(e,o,t){return function(...n){try{let r=n[0];if(void 0===r)r="undefined";else if(null===r)r="null";else if("function"==typeof r)r=r.toString();else if("string"!=typeof r)try{r=JSON.stringify(r)}catch(e){r=r.toString()}o(t?JSON.stringify({method:e,payload:r,arguments:n.slice(1)}):[e+r,...n.slice(1)])}catch(e){f.error(`proxyConsole failed: ${e}`)}}}function x(e,o,t){u=o,m=e,f={...o};const n=`${t}/console`.replace("https://","wss://").replace("http://","ws://");d=new WebSocket(n),d.addEventListener("error",E),d.addEventListener("close",j),function(){for(const e of l)u[e]=A(`console.${e}`,R,!0)}()}function T(e){let o=30;const t=()=>{d?0==d.bufferedAmount||0==o?(e&&y(e),function(){for(const e of l)u[e]=A(`console.${e}`,f.log,!1)}(),d.removeEventListener("error",E),d.removeEventListener("close",j),d.close(1e3,e),d=void 0):(o--,globalThis.setTimeout(t,100)):e&&f&&f.log(e)};t()}function R(e){d&&d.readyState===WebSocket.OPEN?d.send(e):f.log(e)}function E(e){f.error(`[${m}] proxy console websocket error: ${e}`,e)}function j(e){f.debug(`[${m}] proxy console websocket closed: ${e}`,e)}function D(){ke.preferredIcuAsset=C(ke.config);let e="invariant"==ke.config.globalizationMode;if(!e)if(ke.preferredIcuAsset)ke.diagnosticTracing&&b("ICU data archive(s) available, disabling invariant mode");else{if("custom"===ke.config.globalizationMode||"all"===ke.config.globalizationMode||"sharded"===ke.config.globalizationMode){const e="invariant globalization mode is inactive and no ICU data archives are available";throw _(`ERROR: ${e}`),new Error(e)}ke.diagnosticTracing&&b("ICU data archive(s) not available, using invariant globalization mode"),e=!0,ke.preferredIcuAsset=null}const o="DOTNET_SYSTEM_GLOBALIZATION_INVARIANT",t=ke.config.environmentVariables;if(void 0===t[o]&&e&&(t[o]="1"),void 0===t.TZ)try{const e=Intl.DateTimeFormat().resolvedOptions().timeZone||null;e&&(t.TZ=e)}catch(e){w("failed to detect timezone, will fallback to UTC")}}function C(e){var o;if((null===(o=e.resources)||void 0===o?void 0:o.icu)&&"invariant"!=e.globalizationMode){const o=e.applicationCulture||(Me?globalThis.navigator&&globalThis.navigator.languages&&globalThis.navigator.languages[0]:Intl.DateTimeFormat().resolvedOptions().locale);e.applicationCulture||(e.applicationCulture=o);const t=e.resources.icu;let n=null;if("custom"===e.globalizationMode){if(t.length>=1)return t[0].name}else o&&"all"!==e.globalizationMode?"sharded"===e.globalizationMode&&(n=function(e){const o=e.split("-")[0];return"en"===o||["fr","fr-FR","it","it-IT","de","de-DE","es","es-ES"].includes(e)?"icudt_EFIGS.dat":["zh","ko","ja"].includes(o)?"icudt_CJK.dat":"icudt_no_CJK.dat"}(o)):n="icudt.dat";if(n)for(let e=0;e<t.length;e++){const o=t[e];if(o.virtualPath===n)return o.name}}return e.globalizationMode="invariant",null}(new Date).valueOf();const M=class{constructor(e){this.url=e}toString(){return this.url}};async function S(e){if(Se&&"function"!=typeof globalThis.atob){const e="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";globalThis.atob=o=>{const t=String(o).replace(/=+$/,"");let n="";for(let o=0,r=0,s=0;s<t.length;s++){const i=e.indexOf(t.charAt(s));-1!==i&&(r=o%4?64*r+i:i,o++%4&&(n+=String.fromCharCode(255&r>>(-2*o&6))))}return n}}if(Ee){const e=await import(/*! webpackIgnore: true */"process"),o=14;if(e.versions.node.split(".")[0]<o)throw new Error(`NodeJS at '${e.execPath}' has too low version '${e.versions.node}', please use at least ${o}.`)}const o=/*! webpackIgnore: true */import.meta.url,t=o.indexOf("?");var n;if(t>0&&(ke.modulesUniqueQuery=o.substring(t)),ke.scriptUrl=o.replace(/\\/g,"/").replace(/[?#].*/,""),ke.scriptDirectory=(n=ke.scriptUrl).slice(0,n.lastIndexOf("/"))+"/",ke.locateFile=e=>"URL"in globalThis&&globalThis.URL!==M?new URL(e,ke.scriptDirectory).toString():I(e)?e:ke.scriptDirectory+e,ke.fetch_like=U,ke.out=console.log,ke.err=console.error,ke.onDownloadResourceProgress=e.onDownloadResourceProgress,Me&&globalThis.navigator){const e=globalThis.navigator,o=e.userAgentData&&e.userAgentData.brands;o&&o.length>0?ke.isChromium=o.some(e=>"Google Chrome"===e.brand||"Microsoft Edge"===e.brand||"Chromium"===e.brand):e.userAgent&&(ke.isChromium=e.userAgent.includes("Chrome"),ke.isFirefox=e.userAgent.includes("Firefox"))}void 0===globalThis.URL&&(globalThis.URL=M)}async function U(e,o){try{const t="function"==typeof globalThis.fetch;if(Ee){const n=e.startsWith("file://");if(!n&&t)return globalThis.fetch(e,o||{credentials:"same-origin"});g||(p=await import(/*! webpackIgnore: true */"url"),g=await import(/*! webpackIgnore: true */"fs")),n&&(e=p.fileURLToPath(e));const r=await g.promises.readFile(e);return{ok:!0,headers:{length:0,get:()=>null},url:e,arrayBuffer:()=>r,json:()=>JSON.parse(r),text:()=>{throw new Error("NotImplementedException")}}}if(t)return globalThis.fetch(e,o||{credentials:"same-origin"});if("function"==typeof read)return{ok:!0,url:e,headers:{length:0,get:()=>null},arrayBuffer:()=>new Uint8Array(read(e,"binary")),json:()=>JSON.parse(read(e,"utf8")),text:()=>read(e,"utf8")}}catch(o){return{ok:!1,url:e,status:500,headers:{length:0,get:()=>null},statusText:"ERR28: "+o,arrayBuffer:()=>{throw o},json:()=>{throw o},text:()=>{throw o}}}throw new Error("No fetch implementation available")}const P=/^[a-zA-Z][a-zA-Z\d+\-.]*?:\/\//,k=/[a-zA-Z]:[\\/]/;function I(e){return Ee||Se?e.startsWith("/")||e.startsWith("\\")||-1!==e.indexOf("///")||k.test(e):P.test(e)}let O,$=0;const L=[],N=[],z=new Map,F={"js-module-runtime":!0,"js-module-dotnet":!0,"js-module-native":!0,"js-module-diagnostics":!0},W={...F,"js-module-library-initializer":!0},V={...F,dotnetwasm:!0,heap:!0,manifest:!0},B={...W,manifest:!0},J={...W,dotnetwasm:!0},H={dotnetwasm:!0,symbols:!0},Q={...W,dotnetwasm:!0,symbols:!0},q={symbols:!0};function G(e){return!("icu"==e.behavior&&e.name!=ke.preferredIcuAsset)}function Z(e,o,t){null!=o||(o=[]),We(1==o.length,`Expect to have one ${t} asset in resources`);const n=o[0];return n.behavior=t,K(n),e.push(n),n}function K(e){V[e.behavior]&&z.set(e.behavior,e)}function X(e){We(V[e],`Unknown single asset behavior ${e}`);const o=z.get(e);if(o&&!o.resolvedUrl)if(o.resolvedUrl=ke.locateFile(o.name),F[o.behavior]){const e=me(o);e?("string"!=typeof e&&We(!1,"loadBootResource response for 'dotnetjs' type should be a URL string"),o.resolvedUrl=e):o.resolvedUrl=le(o.resolvedUrl,o.behavior)}else if("dotnetwasm"!==o.behavior)throw new Error(`Unknown single asset behavior ${e}`);return o}function Y(e){const o=X(e);return We(o,`Single asset for ${e} not found`),o}let ee=!1;async function oe(){if(!ee){ee=!0,ke.diagnosticTracing&&b("mono_download_assets");try{const e=[],o=[],t=(e,o)=>{!Q[e.behavior]&&G(e)&&ke.expected_instantiated_assets_count++,!J[e.behavior]&&G(e)&&(ke.expected_downloaded_assets_count++,o.push(se(e)))};for(const o of L)t(o,e);for(const e of N)t(e,o);ke.allDownloadsQueued.promise_control.resolve(),Promise.all([...e,...o]).then(()=>{ke.allDownloadsFinished.promise_control.resolve()}).catch(e=>{throw ke.err("Error in mono_download_assets: "+e),Xe(1,e),e}),await ke.runtimeModuleLoaded.promise;const n=async e=>{const o=await e;if(H[o.behavior])return"symbols"===o.behavior&&(await Pe.instantiate_symbols_asset(o),ge(o)),void++ke.actual_downloaded_assets_count;if(o.buffer){if(!Q[o.behavior]){o.buffer&&"object"==typeof o.buffer||We(!1,"asset buffer must be array-like or buffer-like or promise of these"),"string"!=typeof o.resolvedUrl&&We(!1,"resolvedUrl must be string");const e=o.resolvedUrl,t=await o.buffer,n=new Uint8Array(t);ge(o),await Pe.beforeOnRuntimeInitialized.promise,await Pe.afterInstantiateWasm.promise,Pe.instantiate_asset(o,e,n)}}else o.isOptional||We(!1,"Expected asset to have the downloaded buffer"),!J[o.behavior]&&G(o)&&ke.expected_downloaded_assets_count--,!Q[o.behavior]&&G(o)&&ke.expected_instantiated_assets_count--},r=[],s=[];for(const o of e)r.push(n(o));for(const e of o)s.push(n(e));Promise.all(r).then(()=>{Ce||Pe.coreAssetsInMemory.promise_control.resolve()}).catch(e=>{throw ke.err("Error in mono_download_assets: "+e),Xe(1,e),e}),Promise.all(s).then(async()=>{Ce||(await Pe.coreAssetsInMemory.promise,Pe.allAssetsInMemory.promise_control.resolve())}).catch(e=>{throw ke.err("Error in mono_download_assets: "+e),Xe(1,e),e})}catch(e){throw ke.err("Error in mono_download_assets: "+e),e}}}let te=!1;function ne(){if(te)return;te=!0;const e=ke.config,o=[];if(e.assets)for(const o of e.assets)"object"!=typeof o&&We(!1,`asset must be object, it was ${typeof o} : ${o}`),"string"!=typeof o.behavior&&We(!1,"asset behavior must be known string"),"string"!=typeof o.name&&We(!1,"asset name must be string"),o.resolvedUrl&&"string"!=typeof o.resolvedUrl&&We(!1,"asset resolvedUrl could be string"),o.hash&&"string"!=typeof o.hash&&We(!1,"asset resolvedUrl could be string"),o.pendingDownload&&"object"!=typeof o.pendingDownload&&We(!1,"asset pendingDownload could be object"),o.isCore?L.push(o):N.push(o),K(o);else if(e.resources){const t=e.resources;t.wasmNative||We(!1,"resources.wasmNative must be defined"),t.jsModuleNative||We(!1,"resources.jsModuleNative must be defined"),t.jsModuleRuntime||We(!1,"resources.jsModuleRuntime must be defined"),Z(N,t.wasmNative,"dotnetwasm"),Z(o,t.jsModuleNative,"js-module-native"),Z(o,t.jsModuleRuntime,"js-module-runtime"),t.jsModuleDiagnostics&&Z(o,t.jsModuleDiagnostics,"js-module-diagnostics");const n=(e,o,t)=>{const n=e;n.behavior=o,t?(n.isCore=!0,L.push(n)):N.push(n)};if(t.coreAssembly)for(let e=0;e<t.coreAssembly.length;e++)n(t.coreAssembly[e],"assembly",!0);if(t.assembly)for(let e=0;e<t.assembly.length;e++)n(t.assembly[e],"assembly",!t.coreAssembly);if(0!=e.debugLevel&&ke.isDebuggingSupported()){if(t.corePdb)for(let e=0;e<t.corePdb.length;e++)n(t.corePdb[e],"pdb",!0);if(t.pdb)for(let e=0;e<t.pdb.length;e++)n(t.pdb[e],"pdb",!t.corePdb)}if(e.loadAllSatelliteResources&&t.satelliteResources)for(const e in t.satelliteResources)for(let o=0;o<t.satelliteResources[e].length;o++){const r=t.satelliteResources[e][o];r.culture=e,n(r,"resource",!t.coreAssembly)}if(t.coreVfs)for(let e=0;e<t.coreVfs.length;e++)n(t.coreVfs[e],"vfs",!0);if(t.vfs)for(let e=0;e<t.vfs.length;e++)n(t.vfs[e],"vfs",!t.coreVfs);const r=C(e);if(r&&t.icu)for(let e=0;e<t.icu.length;e++){const o=t.icu[e];o.name===r&&n(o,"icu",!1)}if(t.wasmSymbols)for(let e=0;e<t.wasmSymbols.length;e++)n(t.wasmSymbols[e],"symbols",!1)}if(e.appsettings)for(let o=0;o<e.appsettings.length;o++){const t=e.appsettings[o],n=pe(t);"appsettings.json"!==n&&n!==`appsettings.${e.applicationEnvironment}.json`||N.push({name:t,behavior:"vfs",cache:"no-cache",useCredentials:!0})}e.assets=[...L,...N,...o]}async function re(e){const o=await se(e);return await o.pendingDownloadInternal.response,o.buffer}async function se(e){try{return await ie(e)}catch(o){if(!ke.enableDownloadRetry)throw o;if(Se||Ee)throw o;if(e.pendingDownload&&e.pendingDownloadInternal==e.pendingDownload)throw o;if(e.resolvedUrl&&-1!=e.resolvedUrl.indexOf("file://"))throw o;if(o&&404==o.status)throw o;e.pendingDownloadInternal=void 0,await ke.allDownloadsQueued.promise;try{return ke.diagnosticTracing&&b(`Retrying download '${e.name}'`),await ie(e)}catch(o){return e.pendingDownloadInternal=void 0,await new Promise(e=>globalThis.setTimeout(e,100)),ke.diagnosticTracing&&b(`Retrying download (2) '${e.name}' after delay`),await ie(e)}}}async function ie(e){for(;O;)await O.promise;try{++$,$==ke.maxParallelDownloads&&(ke.diagnosticTracing&&b("Throttling further parallel downloads"),O=r());const o=await async function(e){if(e.pendingDownload&&(e.pendingDownloadInternal=e.pendingDownload),e.pendingDownloadInternal&&e.pendingDownloadInternal.response)return e.pendingDownloadInternal.response;if(e.buffer){const o=await e.buffer;return e.resolvedUrl||(e.resolvedUrl="undefined://"+e.name),e.pendingDownloadInternal={url:e.resolvedUrl,name:e.name,response:Promise.resolve({ok:!0,arrayBuffer:()=>o,json:()=>JSON.parse(new TextDecoder("utf-8").decode(o)),text:()=>new TextDecoder("utf-8").decode(o),headers:{get:()=>{}}})},e.pendingDownloadInternal.response}const o=e.loadRemote&&ke.config.remoteSources?ke.config.remoteSources:[""];let t;for(let n of o){n=n.trim(),"./"===n&&(n="");const o=ae(e,n);e.name===o?ke.diagnosticTracing&&b(`Attempting to download '${o}'`):ke.diagnosticTracing&&b(`Attempting to download '${o}' for ${e.name}`);try{e.resolvedUrl=o;const n=ue(e);if(e.pendingDownloadInternal=n,t=await n.response,!t||!t.ok)continue;return t}catch(e){t||(t={ok:!1,url:o,status:0,statusText:""+e});continue}}const n=e.isOptional||e.name.match(/\.pdb$/)&&ke.config.ignorePdbLoadErrors;if(t||We(!1,`Response undefined ${e.name}`),!n){const o=new Error(`download '${t.url}' for ${e.name} failed ${t.status} ${t.statusText}`);throw o.status=t.status,o}w(`optional download '${t.url}' for ${e.name} failed ${t.status} ${t.statusText}`)}(e);return o?(H[e.behavior]||(e.buffer=await o.arrayBuffer(),++ke.actual_downloaded_assets_count),e):e}finally{if(--$,O&&$==ke.maxParallelDownloads-1){ke.diagnosticTracing&&b("Resuming more parallel downloads");const e=O;O=void 0,e.promise_control.resolve()}}}function ae(e,o){let t;return null==o&&We(!1,`sourcePrefix must be provided for ${e.name}`),e.resolvedUrl?t=e.resolvedUrl:(t=""===o?"assembly"===e.behavior||"pdb"===e.behavior?e.name:"resource"===e.behavior&&e.culture&&""!==e.culture?`${e.culture}/${e.name}`:e.name:o+e.name,t=le(ke.locateFile(t),e.behavior)),t&&"string"==typeof t||We(!1,"attemptUrl need to be path or url string"),t}function le(e,o){return ke.modulesUniqueQuery&&B[o]&&(e+=ke.modulesUniqueQuery),e}let ce=0;const de=new Set;function ue(e){try{e.resolvedUrl||We(!1,"Request's resolvedUrl must be set");const o=function(e){let o=e.resolvedUrl;if(ke.loadBootResource){const t=me(e);if(t instanceof Promise)return t;"string"==typeof t&&(o=t)}const t={};return e.cache?t.cache=e.cache:ke.config.disableNoCacheFetch||(t.cache="no-cache"),e.useCredentials?t.credentials="include":!ke.config.disableIntegrityCheck&&e.hash&&(t.integrity=e.hash),ke.fetch_like(o,t)}(e),t={name:e.name,url:e.resolvedUrl,response:o};return de.add(e.name),t.response.then(()=>{"assembly"==e.behavior&&ke.loadedAssemblies.push(e.name),ce++,ke.onDownloadResourceProgress&&ke.onDownloadResourceProgress(ce,de.size)}),t}catch(o){const t={ok:!1,url:e.resolvedUrl,status:500,statusText:"ERR29: "+o,arrayBuffer:()=>{throw o},json:()=>{throw o}};return{name:e.name,url:e.resolvedUrl,response:Promise.resolve(t)}}}const fe={resource:"assembly",assembly:"assembly",pdb:"pdb",icu:"globalization",vfs:"configuration",manifest:"manifest",dotnetwasm:"dotnetwasm","js-module-dotnet":"dotnetjs","js-module-native":"dotnetjs","js-module-runtime":"dotnetjs"};function me(e){var o;if(ke.loadBootResource){const t=null!==(o=e.hash)&&void 0!==o?o:"",n=e.resolvedUrl,r=fe[e.behavior];if(r){const o=ke.loadBootResource(r,e.name,n,t,e.behavior);return"string"==typeof o?function(e){return"string"!=typeof e&&We(!1,"url must be a string"),!I(e)&&0!==e.indexOf("./")&&0!==e.indexOf("../")&&globalThis.URL&&globalThis.document&&globalThis.document.baseURI&&(e=new URL(e,globalThis.document.baseURI).toString()),e}(o):o}}}function ge(e){e.pendingDownloadInternal=null,e.pendingDownload=null,e.buffer=null,e.moduleExports=null}function pe(e){let o=e.lastIndexOf("/");return o>=0&&o++,e.substring(o)}async function he(e){e&&await Promise.all((null!=e?e:[]).map(e=>async function(e){try{const o=e.name;if(!e.moduleExports){const t=le(ke.locateFile(o),"js-module-library-initializer");ke.diagnosticTracing&&b(`Attempting to import '${t}' for ${e}`),e.moduleExports=await import(/*! webpackIgnore: true */t)}ke.libraryInitializers.push({scriptName:o,exports:e.moduleExports})}catch(o){v(`Failed to import library initializer '${e}': ${o}`)}}(e)))}async function be(e,o){if(!ke.libraryInitializers)return;const t=[];for(let n=0;n<ke.libraryInitializers.length;n++){const r=ke.libraryInitializers[n];r.exports[e]&&t.push(we(r.scriptName,e,()=>r.exports[e](...o)))}await Promise.all(t)}async function we(e,o,t){try{await t()}catch(t){throw v(`Failed to invoke '${o}' on library initializer '${e}': ${t}`),Xe(1,t),t}}function ye(e,o){if(e===o)return e;const t={...o};return void 0!==t.assets&&t.assets!==e.assets&&(t.assets=[...e.assets||[],...t.assets||[]]),void 0!==t.resources&&(t.resources=_e(e.resources||{assembly:[],jsModuleNative:[],jsModuleRuntime:[],wasmNative:[]},t.resources)),void 0!==t.environmentVariables&&(t.environmentVariables={...e.environmentVariables||{},...t.environmentVariables||{}}),void 0!==t.runtimeOptions&&t.runtimeOptions!==e.runtimeOptions&&(t.runtimeOptions=[...e.runtimeOptions||[],...t.runtimeOptions||[]]),Object.assign(e,t)}function ve(e,o){if(e===o)return e;const t={...o};return t.config&&(e.config||(e.config={}),t.config=ye(e.config,t.config)),Object.assign(e,t)}function _e(e,o){if(e===o)return e;const t={...o};return void 0!==t.coreAssembly&&(t.coreAssembly=[...e.coreAssembly||[],...t.coreAssembly||[]]),void 0!==t.assembly&&(t.assembly=[...e.assembly||[],...t.assembly||[]]),void 0!==t.lazyAssembly&&(t.lazyAssembly=[...e.lazyAssembly||[],...t.lazyAssembly||[]]),void 0!==t.corePdb&&(t.corePdb=[...e.corePdb||[],...t.corePdb||[]]),void 0!==t.pdb&&(t.pdb=[...e.pdb||[],...t.pdb||[]]),void 0!==t.jsModuleNative&&(t.jsModuleNative=[...e.jsModuleNative||[],...t.jsModuleNative||[]]),void 0!==t.jsModuleDiagnostics&&(t.jsModuleDiagnostics=[...e.jsModuleDiagnostics||[],...t.jsModuleDiagnostics||[]]),void 0!==t.jsModuleRuntime&&(t.jsModuleRuntime=[...e.jsModuleRuntime||[],...t.jsModuleRuntime||[]]),void 0!==t.wasmSymbols&&(t.wasmSymbols=[...e.wasmSymbols||[],...t.wasmSymbols||[]]),void 0!==t.wasmNative&&(t.wasmNative=[...e.wasmNative||[],...t.wasmNative||[]]),void 0!==t.icu&&(t.icu=[...e.icu||[],...t.icu||[]]),void 0!==t.satelliteResources&&(t.satelliteResources=function(e,o){if(e===o)return e;for(const t in o)e[t]=[...e[t]||[],...o[t]||[]];return e}(e.satelliteResources||{},t.satelliteResources||{})),void 0!==t.modulesAfterConfigLoaded&&(t.modulesAfterConfigLoaded=[...e.modulesAfterConfigLoaded||[],...t.modulesAfterConfigLoaded||[]]),void 0!==t.modulesAfterRuntimeReady&&(t.modulesAfterRuntimeReady=[...e.modulesAfterRuntimeReady||[],...t.modulesAfterRuntimeReady||[]]),void 0!==t.extensions&&(t.extensions={...e.extensions||{},...t.extensions||{}}),void 0!==t.vfs&&(t.vfs=[...e.vfs||[],...t.vfs||[]]),Object.assign(e,t)}function Ae(){const e=ke.config;if(e.environmentVariables=e.environmentVariables||{},e.runtimeOptions=e.runtimeOptions||[],e.resources=e.resources||{assembly:[],jsModuleNative:[],jsModuleRuntime:[],wasmNative:[],vfs:[],satelliteResources:{}},e.assets){ke.diagnosticTracing&&b("config.assets is deprecated, use config.resources instead");for(const o of e.assets){const t={};switch(o.behavior){case"assembly":t.assembly=[o];break;case"pdb":t.pdb=[o];break;case"resource":t.satelliteResources={},t.satelliteResources[o.culture]=[o];break;case"icu":t.icu=[o];break;case"symbols":t.wasmSymbols=[o];break;case"vfs":t.vfs=[o];break;case"dotnetwasm":t.wasmNative=[o];break;case"js-module-runtime":t.jsModuleRuntime=[o];break;case"js-module-native":t.jsModuleNative=[o];break;case"js-module-diagnostics":t.jsModuleDiagnostics=[o];break;case"js-module-dotnet":break;default:throw new Error(`Unexpected behavior ${o.behavior} of asset ${o.name}`)}_e(e.resources,t)}}e.debugLevel,void 0===e.virtualWorkingDirectory&&(e.virtualWorkingDirectory=Ue),e.applicationEnvironment||(e.applicationEnvironment="Production"),e.applicationCulture&&(e.environmentVariables.LANG=`${e.applicationCulture}.UTF-8`),Pe.diagnosticTracing=ke.diagnosticTracing=!!e.diagnosticTracing,Pe.waitForDebugger=e.waitForDebugger,ke.maxParallelDownloads=e.maxParallelDownloads||ke.maxParallelDownloads,ke.enableDownloadRetry=void 0!==e.enableDownloadRetry?e.enableDownloadRetry:ke.enableDownloadRetry}let xe=!1;async function Te(e){var o;if(xe)await ke.afterConfigLoaded.promise;else try{if(xe=!0,Ae(),await he(null===(o=ke.config.resources)||void 0===o?void 0:o.modulesAfterConfigLoaded),await be("onRuntimeConfigLoaded",[ke.config]),e.onConfigLoaded)try{await e.onConfigLoaded(ke.config,Oe),Ae()}catch(e){throw _("onConfigLoaded() failed",e),e}Ae(),ke.afterConfigLoaded.promise_control.resolve(ke.config)}catch(o){const t=`Failed to initialize config ${o} ${null==o?void 0:o.stack}`;throw ke.config=e.config=Object.assign(ke.config,{message:t,error:o,isError:!0}),Xe(1,new Error(t)),o}}function Re(){return!!globalThis.navigator&&(ke.isChromium||ke.isFirefox)}"function"==typeof importScripts&&(globalThis.dotnetSidecar=!0);const Ee="object"==typeof process&&"object"==typeof process.versions&&"string"==typeof process.versions.node,je="function"==typeof importScripts,De=je&&"undefined"!=typeof dotnetSidecar,Ce=je&&!De,Me="object"==typeof window||je&&!Ee,Se=!Me&&!Ee,Ue="/";let Pe={},ke={},Ie={},Oe={},$e={},Le=!1;const Ne={},ze={config:Ne},Fe={mono:{},binding:{},internal:$e,module:ze,loaderHelpers:ke,runtimeHelpers:Pe,diagnosticHelpers:Ie,api:Oe};function We(e,o){if(e)return;const t="Assert failed: "+("function"==typeof o?o():o),n=new Error(t);_(t,n),Pe.nativeAbort(n)}function Ve(){return void 0!==ke.exitCode}function Be(){return Pe.runtimeReady&&!Ve()}function Je(){Ve()&&We(!1,`.NET runtime already exited with ${ke.exitCode} ${ke.exitReason}. You can use dotnet.runMain() which doesn't exit the runtime.`),Pe.runtimeReady||We(!1,".NET runtime didn't start yet. Please call dotnet.create() first.")}function He(){Me&&(globalThis.addEventListener("unhandledrejection",eo),globalThis.addEventListener("error",oo))}let Qe,qe;function Ge(){Qe=ze.onAbort,qe=ze.onExit,ze.onAbort=Ke,ze.onExit=Ze}function Ze(e){qe&&qe(e),Xe(e,ke.exitReason)}function Ke(e){Qe&&Qe(e||ke.exitReason),Xe(1,e||ke.exitReason)}function Xe(e,o){var t;const n=o&&"object"==typeof o;e=n&&"number"==typeof o.status?o.status:void 0===e?-1:e;const r=n&&"string"==typeof o.message?o.message:""+o;(o=n?o:Pe.ExitStatus?function(e,o){const t=new Pe.ExitStatus(e);return t.message=o,t.toString=()=>o,t}(e,r):new Error("Exit with code "+e+" "+r)).status=e,o.message||(o.message=r);const s=""+(o.stack||(new Error).stack);try{Object.defineProperty(o,"stack",{get:()=>s})}catch(e){}const i=!!o.silent;if(o.silent=!0,Ve())ke.diagnosticTracing&&b("mono_exit called after exit");else{try{ze.onAbort==Ke&&(ze.onAbort=Qe),ze.onExit==Ze&&(ze.onExit=qe),Me&&(globalThis.removeEventListener("unhandledrejection",eo),globalThis.removeEventListener("error",oo)),Pe.runtimeReady?(Pe.jiterpreter_dump_stats&&Pe.jiterpreter_dump_stats(!1),0===e&&(null===(t=ke.config)||void 0===t?void 0:t.interopCleanupOnExit)&&Pe.forceDisposeProxies(!0,!0)):(ke.diagnosticTracing&&b(`abort_startup, reason: ${o}`),function(e){ke.allDownloadsQueued.promise_control.reject(e),ke.allDownloadsFinished.promise_control.reject(e),ke.afterConfigLoaded.promise_control.reject(e),ke.wasmCompilePromise.promise_control.reject(e),ke.runtimeModuleLoaded.promise_control.reject(e),Pe.dotnetReady&&(Pe.dotnetReady.promise_control.reject(e),Pe.afterInstantiateWasm.promise_control.reject(e),Pe.afterPreRun.promise_control.reject(e),Pe.beforeOnRuntimeInitialized.promise_control.reject(e),Pe.afterOnRuntimeInitialized.promise_control.reject(e),Pe.afterPostRun.promise_control.reject(e))}(o))}catch(e){v("mono_exit A failed",e)}try{i||(function(e,o){if(0!==e&&o){const e=Pe.ExitStatus&&o instanceof Pe.ExitStatus?b:_;"string"==typeof o?e(o):(void 0===o.stack&&(o.stack=(new Error).stack+""),o.message?e(Pe.stringify_as_error_with_stack?Pe.stringify_as_error_with_stack(o.message+"\n"+o.stack):o.message+"\n"+o.stack):e(JSON.stringify(o)))}!Ce&&ke.config&&(ke.config.logExitCode?ke.config.forwardConsole?T("WASM EXIT "+e):y("WASM EXIT "+e):ke.config.forwardConsole&&T())}(e,o),function(e){if(Me&&!Ce&&ke.config&&ke.config.appendElementOnExit&&document){const o=document.createElement("label");o.id="tests_done",0!==e&&(o.style.background="red"),o.innerHTML=""+e,document.body.appendChild(o)}}(e))}catch(e){v("mono_exit B failed",e)}ke.exitCode=e,ke.exitReason||(ke.exitReason=o),!Ce&&Pe.runtimeReady&&ze.runtimeKeepalivePop()}if(ke.config&&ke.config.asyncFlushOnExit&&0===e)throw(async()=>{try{await async function(){if(Ee)try{const e=await import(/*! webpackIgnore: true */"process"),o=e=>new Promise((o,t)=>{e.on("error",t),e.end("","utf8",o)}),t=o(e.stderr),n=o(e.stdout);let r;const s=new Promise(e=>{r=setTimeout(()=>e("timeout"),1e3)});await Promise.race([Promise.all([n,t]),s]),clearTimeout(r)}catch(e){_(`flushing std* streams failed: ${e}`)}}()}finally{Ye(e,o)}})(),o;Ye(e,o)}function Ye(e,o){if(Pe.runtimeReady&&Pe.nativeExit)try{Pe.nativeExit(e)}catch(e){!Pe.ExitStatus||e instanceof Pe.ExitStatus||v("set_exit_code_and_quit_now failed: "+e.toString())}if(0!==e||!Me)throw Ee?process.exit(e):Pe.quit&&Pe.quit(e,o),o}function eo(e){to(e,e.reason,"rejection")}function oo(e){to(e,e.error,"error")}function to(e,o,t){e.preventDefault();try{o||(o=new Error("Unhandled "+t)),void 0===o.stack&&(o.stack=(new Error).stack),o.stack=o.stack+"",o.silent||(_("Unhandled error:",o),Xe(1,o))}catch(e){}}!function(n){if(Le)throw new Error("Loader module already loaded");Le=!0,Pe=n.runtimeHelpers,ke=n.loaderHelpers,Ie=n.diagnosticHelpers,Oe=n.api,$e=n.internal,Object.assign(Oe,{INTERNAL:$e,invokeLibraryInitializers:be}),Object.assign(n.module,{config:ye(Ne,{environmentVariables:{}})});const a={mono_wasm_bindings_is_ready:!1,config:n.module.config,diagnosticTracing:!1,nativeAbort:e=>{throw e||new Error("abort")},nativeExit:e=>{throw new Error("exit:"+e)}},l={gitHash:"297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f",config:n.module.config,diagnosticTracing:!1,maxParallelDownloads:16,enableDownloadRetry:!0,_loaded_files:[],loadedFiles:[],loadedAssemblies:[],libraryInitializers:[],workerNextNumber:1,actual_downloaded_assets_count:0,actual_instantiated_assets_count:0,expected_downloaded_assets_count:0,expected_instantiated_assets_count:0,afterConfigLoaded:r(),allDownloadsQueued:r(),allDownloadsFinished:r(),wasmCompilePromise:r(),runtimeModuleLoaded:r(),loadingWorkers:r(),is_exited:Ve,is_runtime_running:Be,assert_runtime_running:Je,mono_exit:Xe,createPromiseController:r,getPromiseController:s,assertIsControllablePromise:i,mono_download_assets:oe,resolve_single_asset_path:Y,setup_proxy_console:x,set_thread_prefix:h,installUnhandledErrorHandler:He,retrieve_asset_download:re,invokeLibraryInitializers:be,isDebuggingSupported:Re,exceptionsFinal:e,simd:t,relaxedSimd:o};Object.assign(Pe,a),Object.assign(ke,l)}(Fe);let no,ro,so,io=!1,ao=!1;async function lo(e){if(!ao){if(ao=!0,Me&&ke.config.forwardConsole&&void 0!==globalThis.WebSocket&&x("main",globalThis.console,globalThis.location.origin),ze||We(!1,"Null moduleConfig"),ke.config||We(!1,"Null moduleConfig.config"),"function"==typeof e){const o=e(Fe.api);if(o.ready)throw new Error("Module.ready couldn't be redefined.");Object.assign(ze,o),ve(ze,o)}else{if("object"!=typeof e)throw new Error("Can't use moduleFactory callback of createDotnetRuntime function.");ve(ze,e)}await S(ze)}}async function co(e){return await lo(e),ke.config.exitOnUnhandledError&&He(),Ge(),async function(){var e;await Te(ze),ne();const o=uo();(async function(){try{const e=Y("dotnetwasm");await se(e),e&&e.pendingDownloadInternal&&e.pendingDownloadInternal.response||We(!1,"Can't load dotnet.native.wasm");const o=await e.pendingDownloadInternal.response,t=o.headers&&o.headers.get?o.headers.get("Content-Type"):void 0;let n;if("function"==typeof WebAssembly.compileStreaming&&"application/wasm"===t)n=await WebAssembly.compileStreaming(o);else{Me&&"application/wasm"!==t&&v('WebAssembly resource does not have the expected content type "application/wasm", so falling back to slower ArrayBuffer instantiation.');const e=await o.arrayBuffer();ke.diagnosticTracing&&b("instantiate_wasm_module buffered"),n=Se?await Promise.resolve(new WebAssembly.Module(e)):await WebAssembly.compile(e)}e.pendingDownloadInternal=null,e.pendingDownload=null,e.buffer=null,e.moduleExports=null,ke.wasmCompilePromise.promise_control.resolve(n)}catch(e){ke.wasmCompilePromise.promise_control.reject(e)}})(),setTimeout(async()=>{try{D(),await oe()}catch(e){Xe(1,e)}},0);const t=await Promise.all(o);return await fo(t),await Pe.dotnetReady.promise,await he(null===(e=ke.config.resources)||void 0===e?void 0:e.modulesAfterRuntimeReady),await be("onRuntimeReady",[Fe.api]),Oe}()}function uo(){const e=Y("js-module-runtime"),o=Y("js-module-native");if(no&&ro)return[no,ro,so];"object"==typeof e.moduleExports?no=e.moduleExports:(ke.diagnosticTracing&&b(`Attempting to import '${e.resolvedUrl}' for ${e.name}`),no=import(/*! webpackIgnore: true */e.resolvedUrl)),"object"==typeof o.moduleExports?ro=o.moduleExports:(ke.diagnosticTracing&&b(`Attempting to import '${o.resolvedUrl}' for ${o.name}`),ro=import(/*! webpackIgnore: true */o.resolvedUrl));const t=X("js-module-diagnostics");return t&&("object"==typeof t.moduleExports?so=t.moduleExports:(ke.diagnosticTracing&&b(`Attempting to import '${t.resolvedUrl}' for ${t.name}`),so=import(/*! webpackIgnore: true */t.resolvedUrl))),[no,ro,so]}async function fo(e){const{initializeExports:o,initializeReplacements:t,configureRuntimeStartup:n,configureEmscriptenStartup:r,configureWorkerStartup:s,setRuntimeGlobals:i,passEmscriptenInternals:a}=e[0],{default:l}=e[1],c=e[2];i(Fe),o(Fe),c&&c.setRuntimeGlobals(Fe),await n(ze),ke.runtimeModuleLoaded.promise_control.resolve(),l(()=>(Object.assign(ze,{__dotnet_runtime:{initializeReplacements:t,configureEmscriptenStartup:r,configureWorkerStartup:s,passEmscriptenInternals:a}}),ze)).catch(e=>{if(e.message&&e.message.toLowerCase().includes("out of memory"))throw new Error(".NET runtime has failed to start, because too much memory was requested. Please decrease the memory by adjusting EmccMaximumHeapSize.");throw e})}Ce&&async function(){(function(){const e=new MessageChannel,o=e.port1,t=e.port2;o.addEventListener("message",e=>{!function(e){const o=JSON.parse(e.config),t=JSON.parse(e.monoThreadInfo);ze.config=o,ze.wasmModule=e.wasmModule,ze.wasmMemory=e.wasmMemory,ze.handlers=e.handlers,io?ke.diagnosticTracing&&b("mono config already received"):(ye(ke.config,o),Pe.monoThreadInfo=t,Ae(),ke.diagnosticTracing&&b("mono config received"),io=!0,ke.afterConfigLoaded.promise_control.resolve(ke.config),Me&&o.forwardConsole&&void 0!==globalThis.WebSocket&&ke.setup_proxy_console("worker-idle",console,globalThis.location.origin))}(e.data),o.close(),t.close()},{once:!0}),o.start(),self.postMessage({[a]:{monoCmd:"preload",port:t}},[t])})(),await ke.afterConfigLoaded.promise,function(){const e=ke.config;e.assets||We(!1,"config.assets must be defined");for(const o of e.assets)K(o),q[o.behavior]&&N.push(o)}();const e=uo(),o=await Promise.all(e);return globalThis.name="em-pthread",await fo(o),ke.config.exitOnUnhandledError&&He(),Ge(),Me&&ke.config.forwardConsole&&void 0!==globalThis.WebSocket&&x("main",globalThis.console,globalThis.location.origin),await S(ze),await oe(),self.dispatchEvent(new MessageEvent("message",{data:{cmd:1,handlers:ze.handlers,wasmMemory:ze.wasmMemory,wasmModule:ze.wasmModule}})),ze}().catch(e=>Xe(1,e));const mo=new class{withModuleConfig(e){try{return ve(ze,e),this}catch(e){throw Xe(1,e),e}}withInterpreterPgo(e,o){try{return ye(Ne,{interpreterPgo:e,interpreterPgoSaveDelay:o}),Ne.runtimeOptions?Ne.runtimeOptions.push("--interp-pgo-recording"):Ne.runtimeOptions=["--interp-pgo-recording"],this}catch(e){throw Xe(1,e),e}}withConfig(e){try{return ye(Ne,e),this}catch(e){throw Xe(1,e),e}}withConfigSrc(e){return this}withVirtualWorkingDirectory(e){try{return e&&"string"==typeof e||We(!1,"must be directory path"),ye(Ne,{virtualWorkingDirectory:e}),this}catch(e){throw Xe(1,e),e}}withEnvironmentVariable(e,o){try{const t={};return t[e]=o,ye(Ne,{environmentVariables:t}),this}catch(e){throw Xe(1,e),e}}withEnvironmentVariables(e){try{return e&&"object"==typeof e||We(!1,"must be dictionary object"),ye(Ne,{environmentVariables:e}),this}catch(e){throw Xe(1,e),e}}withDiagnosticTracing(e){try{return"boolean"!=typeof e&&We(!1,"must be boolean"),ye(Ne,{diagnosticTracing:e}),this}catch(e){throw Xe(1,e),e}}withDebugging(e){try{return null!=e&&"number"==typeof e||We(!1,"must be number"),ye(Ne,{debugLevel:e}),this}catch(e){throw Xe(1,e),e}}withApplicationArguments(...e){try{return e&&Array.isArray(e)||We(!1,"must be array of strings"),ye(Ne,{applicationArguments:e}),this}catch(e){throw Xe(1,e),e}}withRuntimeOptions(e){try{return e&&Array.isArray(e)||We(!1,"must be array of strings"),Ne.runtimeOptions?Ne.runtimeOptions.push(...e):Ne.runtimeOptions=e,this}catch(e){throw Xe(1,e),e}}withMainAssembly(e){try{return ye(Ne,{mainAssemblyName:e}),this}catch(e){throw Xe(1,e),e}}withApplicationArgumentsFromQuery(){try{if(!globalThis.window)throw new Error("Missing window to the query parameters from");if(void 0===globalThis.URLSearchParams)throw new Error("URLSearchParams is supported");const e=new URLSearchParams(globalThis.window.location.search).getAll("arg");return this.withApplicationArguments(...e)}catch(e){throw Xe(1,e),e}}withApplicationEnvironment(e){try{return ye(Ne,{applicationEnvironment:e}),this}catch(e){throw Xe(1,e),e}}withApplicationCulture(e){try{return ye(Ne,{applicationCulture:e}),this}catch(e){throw Xe(1,e),e}}withResourceLoader(e){try{return ke.loadBootResource=e,this}catch(e){throw Xe(1,e),e}}async download(){try{await async function(){lo(ze),await Te(ze),ne(),D(),oe(),await ke.allDownloadsFinished.promise}()}catch(e){throw Xe(1,e),e}}async create(){try{return this.instance||(this.instance=await async function(){return await co(ze),Fe.api}()),this.instance}catch(e){throw Xe(1,e),e}}run(){return this.runMainAndExit()}async runMainAndExit(){try{return ze.config||We(!1,"Null moduleConfig.config"),this.instance||await this.create(),this.instance.runMainAndExit()}catch(e){throw Xe(1,e),e}}async runMain(){try{return ze.config||We(!1,"Null moduleConfig.config"),this.instance||await this.create(),this.instance.runMain()}catch(e){throw Xe(1,e),e}}},go=Xe,po=co;Se||"function"==typeof globalThis.URL||We(!1,"This browser/engine doesn't support URL API. Please use a modern version."),"function"!=typeof globalThis.BigInt64Array&&We(!1,"This browser/engine doesn't support BigInt64Array API. Please use a modern version. See also https://learn.microsoft.com/aspnet/core/blazor/supported-platforms"),globalThis.performance&&"function"==typeof globalThis.performance.now||We(!1,"This browser/engine doesn't support performance.now. Please use a modern version."),Se||globalThis.crypto&&"object"==typeof globalThis.crypto.subtle||We(!1,"This engine doesn't support crypto.subtle. Please use a modern version."),Se||globalThis.crypto&&"function"==typeof globalThis.crypto.getRandomValues||We(!1,"This engine doesn't support crypto.getRandomValues. Please use a modern version."),Ee&&"function"!=typeof process.exit&&We(!1,"This engine doesn't support process.exit. Please use a modern version."),mo.withConfig(/*json-start*/{
  "mainAssemblyName": "Sample.Blazor",
  "resources": {
    "hash": "sha256-V9/c+A2/hVXbxWZ6tKM0w8AqYBBe9pLopmmHXyufqJ4=",
    "jsModuleNative": [
      {
        "name": "dotnet.native.heqq4zp84x.js"
      }
    ],
    "jsModuleRuntime": [
      {
        "name": "dotnet.runtime.uyfhwbfd13.js"
      }
    ],
    "wasmNative": [
      {
        "name": "dotnet.native.4hy70do6b8.wasm",
        "hash": "sha256-uAGmLXYYZk6biCC6LzU1dhvBH2SkCU+is+nmy78c2ms=",
        "cache": "force-cache"
      }
    ],
    "icu": [
      {
        "virtualPath": "icudt_CJK.dat",
        "name": "icudt_CJK.5lgyv9xn0b.dat",
        "hash": "sha256-eZuX0pntrUwNrAmFCMwpxJjFA3/Myi/rW2x9mEZ+Mbg=",
        "cache": "force-cache"
      },
      {
        "virtualPath": "icudt_EFIGS.dat",
        "name": "icudt_EFIGS.xyuimhy3ww.dat",
        "hash": "sha256-SQcxb+bdx2UXUCU9tFdOWCr4Ctk64xghCnr0JGLWWKQ=",
        "cache": "force-cache"
      },
      {
        "virtualPath": "icudt_no_CJK.dat",
        "name": "icudt_no_CJK.h0en30vv0c.dat",
        "hash": "sha256-T8YllylpxyWp9Aq4AiF+BMAxKXqYyzWB9RA5RqY19vs=",
        "cache": "force-cache"
      }
    ],
    "coreAssembly": [
      {
        "payloadSize": 48720,
        "virtualPath": "System.Runtime.InteropServices.JavaScript.wasm",
        "name": "System.Runtime.InteropServices.JavaScript.ln0sbv5zfu.wasm",
        "hash": "sha256-rzbDI4jPZ8OzoC0AA+xoHEMRw/z91sKY+8aoFqonN1o=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 2475088,
        "virtualPath": "System.Private.CoreLib.wasm",
        "name": "System.Private.CoreLib.s9a3iw4l2s.wasm",
        "hash": "sha256-QFeiDyBo5IXG432VuXC8OP0yHsPTJFF5/I+0I1KjM9g=",
        "cache": "force-cache"
      }
    ],
    "assembly": [
      {
        "payloadSize": 506448,
        "virtualPath": "AGUI.Abstractions.wasm",
        "name": "AGUI.Abstractions.fv0kj5yb5b.wasm",
        "hash": "sha256-a0g4TUTTG7gUSEN4RgWYvALBoqqB7216Ri/bTI7qrl0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 11344,
        "virtualPath": "AGUI.Client.wasm",
        "name": "AGUI.Client.m0pa14zeax.wasm",
        "hash": "sha256-Jn7QBqEsrRgoFNyVKyZzwmceE05KiRH9aFyvwTmZJKU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 11344,
        "virtualPath": "AGUI.Formatting.wasm",
        "name": "AGUI.Formatting.idgz11lkcu.wasm",
        "hash": "sha256-ptIqQD+dQKlVn4BWvMRVa7g6zaIY54RAbPaVOO3r8B4=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 47184,
        "virtualPath": "AGUI.Server.wasm",
        "name": "AGUI.Server.n2nwfjuuyb.wasm",
        "hash": "sha256-zzdfJgHLCDtcg0nmt1M3OESH7GNehSwpye3MfeNa2+k=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 5734480,
        "virtualPath": "DocumentFormat.OpenXml.wasm",
        "name": "DocumentFormat.OpenXml.uwki9t226b.wasm",
        "hash": "sha256-oujqRQjYEPbkotEwlafuze3Sh9mnjTs+eLzrhyxHqgA=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 286288,
        "virtualPath": "DocumentFormat.OpenXml.Framework.wasm",
        "name": "DocumentFormat.OpenXml.Framework.3y4cix1wag.wasm",
        "hash": "sha256-CypGlaNDLt0dZ8sG5lI3QRI/Xcl95IrZ47H35p1Ci74=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 30288,
        "virtualPath": "ExcelNumberFormat.wasm",
        "name": "ExcelNumberFormat.2uwnvs0ix9.wasm",
        "hash": "sha256-BgtlzHk2zBHKIzFujP2j/DxKTiRcdSHn8TL2cYyS/kE=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 29264,
        "virtualPath": "HarfBuzzSharp.wasm",
        "name": "HarfBuzzSharp.215edmhkfj.wasm",
        "hash": "sha256-Cpq2jQAfFUPdgUSyKGXjRQl6u67+9G2tqx0a0QFfdW4=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 492624,
        "virtualPath": "Markdig.wasm",
        "name": "Markdig.t3ezb5xnpi.wasm",
        "hash": "sha256-195deXQhcXDYGKT6r9pE+ZDzEeK3/5JlIqawiswC/9c=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 307280,
        "virtualPath": "Microsoft.AspNetCore.Components.wasm",
        "name": "Microsoft.AspNetCore.Components.54iujtz9xe.wasm",
        "hash": "sha256-y1FmSuufXbnQZn3bdBo2XOwRDSg8EoD10+dgHp7HwpY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 119376,
        "virtualPath": "Microsoft.AspNetCore.Components.Web.wasm",
        "name": "Microsoft.AspNetCore.Components.Web.qjbh6ty1bx.wasm",
        "hash": "sha256-SvHnzT5zfMnSHZdOiovFYFbvnJlCABTnbJvjkAmlFQY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 146000,
        "virtualPath": "Microsoft.AspNetCore.Components.WebAssembly.wasm",
        "name": "Microsoft.AspNetCore.Components.WebAssembly.x7qr112jwo.wasm",
        "hash": "sha256-gx2LErfixVqVDbZdJEUdjRPxzgu7/rlpl63xN2x3q28=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 75344,
        "virtualPath": "Microsoft.Extensions.AI.wasm",
        "name": "Microsoft.Extensions.AI.2utu2gelr1.wasm",
        "hash": "sha256-dmuPv6r39Ty8GenbusLcCoYk1Zv09c4ksA6eyHWfN/w=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 474192,
        "virtualPath": "Microsoft.Extensions.AI.Abstractions.wasm",
        "name": "Microsoft.Extensions.AI.Abstractions.1z98s3ikz1.wasm",
        "hash": "sha256-g3OpugbNP7HEMfnLEB3krVGeDmyrkWduArtNTQtXTPQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 68176,
        "virtualPath": "Microsoft.Extensions.AI.OpenAI.wasm",
        "name": "Microsoft.Extensions.AI.OpenAI.bzxq7wzjg2.wasm",
        "hash": "sha256-hwWhZ48BN1QvEQHBrDeX31N6oIC278S9AKmMoP44Aas=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 8784,
        "virtualPath": "Microsoft.Extensions.Configuration.wasm",
        "name": "Microsoft.Extensions.Configuration.e6rfa9mvfw.wasm",
        "hash": "sha256-qprAZs11QknnNWs31jrjGmWxdUsXL6dZqWOH/WHzx8s=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 12880,
        "virtualPath": "Microsoft.Extensions.Configuration.EnvironmentVariables.wasm",
        "name": "Microsoft.Extensions.Configuration.EnvironmentVariables.vaqacjgd1g.wasm",
        "hash": "sha256-WWSvU1JDlu+bkUC9QASXcgI6FBxn6nqhoi+goYlADAM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 9808,
        "virtualPath": "Microsoft.Extensions.Configuration.Json.wasm",
        "name": "Microsoft.Extensions.Configuration.Json.q81lkglnox.wasm",
        "hash": "sha256-it2ZhBMdA01nWq87yJoqpIh2zzD4VlW5qVKw+RKqPzw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 55376,
        "virtualPath": "Microsoft.Extensions.DependencyInjection.wasm",
        "name": "Microsoft.Extensions.DependencyInjection.dhwo45g1sz.wasm",
        "hash": "sha256-j007z8I2LOHItarwb//LY+YHV3gIa/FB/ZDu931aiNA=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 14928,
        "virtualPath": "Microsoft.Extensions.Diagnostics.wasm",
        "name": "Microsoft.Extensions.Diagnostics.es1aeztafo.wasm",
        "hash": "sha256-jrG0mdpst0h6GpNSYnKL6CGIpoqljOAai75Nx5vueow=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 19536,
        "virtualPath": "Microsoft.Extensions.Logging.wasm",
        "name": "Microsoft.Extensions.Logging.xpk1ev67m1.wasm",
        "hash": "sha256-2xbW12ofAh3V+8qjEjO/gQTbvTKG7/woocum9yc1/xU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 50768,
        "virtualPath": "Microsoft.JSInterop.wasm",
        "name": "Microsoft.JSInterop.2fudujm0q7.wasm",
        "hash": "sha256-PkX2gy5qUAEv87GZT/1HIKmWDlN7NXdecvZXx9Vaotw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 11856,
        "virtualPath": "Microsoft.JSInterop.WebAssembly.wasm",
        "name": "Microsoft.JSInterop.WebAssembly.kthmj8ue8z.wasm",
        "hash": "sha256-uHbb5b7vnE0GwS6Qws3ipDRp2E0UWNZ9G2JJrz8Au4U=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 36944,
        "virtualPath": "Microsoft.Maui.Graphics.wasm",
        "name": "Microsoft.Maui.Graphics.96848xlddg.wasm",
        "hash": "sha256-Yb5h9i8DCsdZbL6kCgFGR+P3nQ+HYX2yk1D7u4O4MBs=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 2207824,
        "virtualPath": "OpenAI.wasm",
        "name": "OpenAI.z5efls8kbl.wasm",
        "hash": "sha256-iWVs+yltTqWGKPX9H765lUFS0YxStLnEFV/XSjlS8V8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 101968,
        "virtualPath": "Shiny.Audio.wasm",
        "name": "Shiny.Audio.buslrc7aa2.wasm",
        "hash": "sha256-QyANhx6U/QB6XxgKIM8vTpxgxQW7XQ+kN2966KU4FqE=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 35920,
        "virtualPath": "Shiny.Core.wasm",
        "name": "Shiny.Core.e4yvzq66e2.wasm",
        "hash": "sha256-grbtEAR9bfnSnhPqm3TZ0BE1R9XAsuVtJsx/DBJ9u8I=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 15952,
        "virtualPath": "Shiny.Core.Blazor.wasm",
        "name": "Shiny.Core.Blazor.k02z74lyp8.wasm",
        "hash": "sha256-9LugIJWvpzUCeN+3TB/sxVEbkp+hLCSKjYbZddK2/MA=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 5200,
        "virtualPath": "Shiny.Extensions.DependencyInjection.wasm",
        "name": "Shiny.Extensions.DependencyInjection.i5q0rj6mlj.wasm",
        "hash": "sha256-ZosjyoJE9ghpQjCG8VU1HS8eoFr7oi9jmg2xg4lFy2g=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 6736,
        "virtualPath": "Shiny.Extensions.Serialization.wasm",
        "name": "Shiny.Extensions.Serialization.ddcoxxvc7h.wasm",
        "hash": "sha256-X9Y4HG+pYannTdKNQXVxC8BC/IKRsde+Bt5sZwMo0g4=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 11856,
        "virtualPath": "Shiny.Extensions.Stores.wasm",
        "name": "Shiny.Extensions.Stores.sjg80jm3t4.wasm",
        "hash": "sha256-OK6smgheummAkvzkOVD34nvZLnwQc0ucrI/LU6oZHQQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 35920,
        "virtualPath": "Shiny.Gamepad.wasm",
        "name": "Shiny.Gamepad.fzsw0hnr20.wasm",
        "hash": "sha256-RZEm8JbdjDa9snBGl4k3s99vwDtcLOt5ZwGJiwqDoDg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 25168,
        "virtualPath": "Shiny.Gamepad.Blazor.wasm",
        "name": "Shiny.Gamepad.Blazor.prq2bz66h0.wasm",
        "hash": "sha256-+9Se5HubtOq+cawjv1tq1+Apn6LilJxood68pfutvi8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 63056,
        "virtualPath": "Shiny.Speech.wasm",
        "name": "Shiny.Speech.w3bzwfss3k.wasm",
        "hash": "sha256-/J6EJEWOnhFqTuVGXX8r9dhzQA0x4UrXQ6zmhoziT3Y=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 17488,
        "virtualPath": "Shiny.Speech.Cloud.wasm",
        "name": "Shiny.Speech.Cloud.i9qlsnrifv.wasm",
        "hash": "sha256-NgB0j8FUZcxoMZXTwNWabKGI3mAC9P8ZAUZ3T5C6Kak=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 125008,
        "virtualPath": "SkiaSharp.wasm",
        "name": "SkiaSharp.eoxrk98gbd.wasm",
        "hash": "sha256-PrvfG6EIsxF6X3Dlzm8+jDZEFXFgR659UySS/fCspoo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 14416,
        "virtualPath": "SkiaSharp.HarfBuzz.wasm",
        "name": "SkiaSharp.HarfBuzz.0igbwcd1kr.wasm",
        "hash": "sha256-uPcxGyweFSisRtxwEuouSe6BZli8sqQsle7jALFgOJ0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 36432,
        "virtualPath": "SkiaSharp.Views.Blazor.wasm",
        "name": "SkiaSharp.Views.Blazor.ktxlcljniv.wasm",
        "hash": "sha256-eI5GnWYsHyMMnpaLBBeuWS9bXLjyPXrqIndk97NL1rc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 171600,
        "virtualPath": "System.ClientModel.wasm",
        "name": "System.ClientModel.vc618kvxow.wasm",
        "hash": "sha256-kSHMLPLH+DCmEGa8fNe96J6KKA8jE+UxGl3aHxeCqIU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 72272,
        "virtualPath": "System.IO.Packaging.wasm",
        "name": "System.IO.Packaging.0y5yhe5kfq.wasm",
        "hash": "sha256-mEuwjQ/6fHU5LQcZnuDYbGd64FLOLia+IhwNlZh+DIQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 9808,
        "virtualPath": "System.Memory.Data.wasm",
        "name": "System.Memory.Data.qrj4cc4e1m.wasm",
        "hash": "sha256-FjkTmCUq9GAUu/3qpiYO3Pa9svdqSUh4Hh9Diuw5MCM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 515664,
        "virtualPath": "zxing.wasm",
        "name": "zxing.5za447b9i3.wasm",
        "hash": "sha256-b//Hi+0+jC3+vJNEtqUPIc7gkBCWf0fV1q4zHJnXG+c=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 6224,
        "virtualPath": "Microsoft.Extensions.Configuration.Abstractions.wasm",
        "name": "Microsoft.Extensions.Configuration.Abstractions.gol3euaj3d.wasm",
        "hash": "sha256-gPYEp70ZmrxYlpLQw7hcxdmIbQ6vmluxLP8cfyoVWzo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 30800,
        "virtualPath": "Microsoft.Extensions.DependencyInjection.Abstractions.wasm",
        "name": "Microsoft.Extensions.DependencyInjection.Abstractions.8rf9df2f6i.wasm",
        "hash": "sha256-/J4apVob/+K6ommLZItJPEnbZn0SVuPzROcMn42jneM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 8272,
        "virtualPath": "Microsoft.Extensions.Diagnostics.Abstractions.wasm",
        "name": "Microsoft.Extensions.Diagnostics.Abstractions.qz20gv1zfo.wasm",
        "hash": "sha256-2jQ7jiew9q+5Ke8i4fl+RClN1kk9u0ejlFTCHyIWg4Q=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 5200,
        "virtualPath": "Microsoft.Extensions.Hosting.Abstractions.wasm",
        "name": "Microsoft.Extensions.Hosting.Abstractions.wgrd77yf8o.wasm",
        "hash": "sha256-UI/VpVCSQq1k6851I2nIRybFHWT0BJkz8pnAhtB+6fs=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 34384,
        "virtualPath": "Microsoft.Extensions.Logging.Abstractions.wasm",
        "name": "Microsoft.Extensions.Logging.Abstractions.6dt0jwbrdb.wasm",
        "hash": "sha256-qnebmAu4D4lxwOJvJ8BYotp5zLGQJymWm00OWBfkT/Q=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 26704,
        "virtualPath": "Microsoft.Extensions.Options.wasm",
        "name": "Microsoft.Extensions.Options.nvltry3500.wasm",
        "hash": "sha256-A0dXiHpr0hMGvUujN7Ot5KwERUypRjBkfqfN9mxMiSY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 11344,
        "virtualPath": "Microsoft.Extensions.Primitives.wasm",
        "name": "Microsoft.Extensions.Primitives.1cw8f4prw0.wasm",
        "hash": "sha256-T1vljupCAO//4Au7oNib235dVE8HSLpLlZVTjVV5Gtg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 5712,
        "virtualPath": "System.Collections.Concurrent.wasm",
        "name": "System.Collections.Concurrent.a51u7tp5ck.wasm",
        "hash": "sha256-TixZRk4PnxB2DUMwTTNDLYUr/jsRL/ncpEU0Bp1Q1Yo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 56400,
        "virtualPath": "System.Collections.Immutable.wasm",
        "name": "System.Collections.Immutable.czomp29mbr.wasm",
        "hash": "sha256-+Di+KfScxms1ewV6XuY4U9Adrs8kJSJB+/ycgboLKl8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 9808,
        "virtualPath": "System.Collections.NonGeneric.wasm",
        "name": "System.Collections.NonGeneric.uk0a9x83rr.wasm",
        "hash": "sha256-bi5nY+MAhbEIGz7TITezFmbb6ULqmENf8x+odb5XyU8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 10320,
        "virtualPath": "System.Collections.Specialized.wasm",
        "name": "System.Collections.Specialized.wd7ra3a9pz.wasm",
        "hash": "sha256-3IsQW1tREkWoK92m+EgJSKcGgfq/MOPemDLnl4CT8uc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 59472,
        "virtualPath": "System.Collections.wasm",
        "name": "System.Collections.6te0m3c4n7.wasm",
        "hash": "sha256-BjObkfJ0vJGlJ3mKmPRE+VsVAaa5S5sw1ZqhBgGC96E=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 6736,
        "virtualPath": "System.ComponentModel.Annotations.wasm",
        "name": "System.ComponentModel.Annotations.rmm64iio7v.wasm",
        "hash": "sha256-E+QyowrYD3dByTKrGgEl8qXjjWwi5JhqFolc7M5DY6Y=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 8784,
        "virtualPath": "System.ComponentModel.Primitives.wasm",
        "name": "System.ComponentModel.Primitives.32pukyneae.wasm",
        "hash": "sha256-WyYkqoYNTC4FReassL0AH4EFJhEGd0sd5q7pq+SM6/M=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 90704,
        "virtualPath": "System.ComponentModel.TypeConverter.wasm",
        "name": "System.ComponentModel.TypeConverter.wldjae5nss.wasm",
        "hash": "sha256-XOLdFKHX7YOFaE/p8zbB64mR/TpzuengFt5J5lSKUdE=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 4688,
        "virtualPath": "System.ComponentModel.wasm",
        "name": "System.ComponentModel.er3kikotc9.wasm",
        "hash": "sha256-9s3Ih1he7fvE86Ah8CLHgkOcDwNjdQ2jMduoQFbCk3M=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 14416,
        "virtualPath": "System.Console.wasm",
        "name": "System.Console.86k1dizl7a.wasm",
        "hash": "sha256-oL6op/M0UZeY3yOXOUf2EosXx0HBKYiTlASgZqcj2Uo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 155216,
        "virtualPath": "System.Diagnostics.DiagnosticSource.wasm",
        "name": "System.Diagnostics.DiagnosticSource.xrpr05s8bo.wasm",
        "hash": "sha256-Pa9bHyTFufB8dA2hSTQWiF5t8foCWMpvEz8Bi2w1gP4=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 17488,
        "virtualPath": "System.Diagnostics.TraceSource.wasm",
        "name": "System.Diagnostics.TraceSource.6ov7b0es21.wasm",
        "hash": "sha256-Fmcn7hpw/7tuxZxTgyRQzCuS2dfmqry2aw7sfL/Z6Yc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 10320,
        "virtualPath": "System.Drawing.Primitives.wasm",
        "name": "System.Drawing.Primitives.myh2yecqe9.wasm",
        "hash": "sha256-bmEXg2X9cRdipHEVPgT94op5cxxG6ANk9+MZfUQ3vBs=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 4688,
        "virtualPath": "System.Drawing.wasm",
        "name": "System.Drawing.3bol086sgb.wasm",
        "hash": "sha256-sRGmaSBlOf/bQnTB1qXnbF0bok44BoRdRtQlNm8PzRg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 137808,
        "virtualPath": "System.IO.Compression.wasm",
        "name": "System.IO.Compression.1rjrqk0tnb.wasm",
        "hash": "sha256-Q/m8drLh1L76BUdWfxPG5UyOggsV0fm6wQBzOdj6hvY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 30288,
        "virtualPath": "System.IO.Pipelines.wasm",
        "name": "System.IO.Pipelines.7ov5n36tnn.wasm",
        "hash": "sha256-lzIMi0piuq5fwj9TmWfk59D22oZd2A2/kyPY31I3vBc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 7760,
        "virtualPath": "System.Linq.AsyncEnumerable.wasm",
        "name": "System.Linq.AsyncEnumerable.1pkc4reg9y.wasm",
        "hash": "sha256-O1x5RRecPfCatA/NWMtApCq69KDuMFE5tru+NhqJ9+4=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 354896,
        "virtualPath": "System.Linq.Expressions.wasm",
        "name": "System.Linq.Expressions.rm3swjdbs2.wasm",
        "hash": "sha256-nSIJwdYc9vOMrAThUYvm+/sHMvISRahjFM1Ui4E79hc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 94288,
        "virtualPath": "System.Linq.wasm",
        "name": "System.Linq.kf1pvmjao6.wasm",
        "hash": "sha256-gOWMkKyfW3LuxbV+af3oNDC0aBkseDsCeGptqskxGgU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 18000,
        "virtualPath": "System.Memory.wasm",
        "name": "System.Memory.2si6zf8g40.wasm",
        "hash": "sha256-bjyamqKRsq+aCeF4UqfE+a3HPh1LoRrU+Zg3as/cUM0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 12880,
        "virtualPath": "System.Net.Http.Json.wasm",
        "name": "System.Net.Http.Json.enrf2vsw1l.wasm",
        "hash": "sha256-RuhUarooNCGKYPIY7rdyzKg7k1iykDYg2jCh6XYU2so=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 188496,
        "virtualPath": "System.Net.Http.wasm",
        "name": "System.Net.Http.u25bt6yxda.wasm",
        "hash": "sha256-dmOqkqxZ9wo+Okmz1hvotMCE67ASLPZ/FaYt4BCBzcU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 35408,
        "virtualPath": "System.Net.Mail.wasm",
        "name": "System.Net.Mail.k8err68nlu.wasm",
        "hash": "sha256-1JNUq1Fgk3AsNaguZQKzj4SE/ddlcwHo5lFZsASZvM0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 7760,
        "virtualPath": "System.Net.Primitives.wasm",
        "name": "System.Net.Primitives.9nhozrclla.wasm",
        "hash": "sha256-q0Excp5XSHLdxmNT3CcrXcpIEBjhkpgkgH8bkEuFitY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 18000,
        "virtualPath": "System.Net.ServerSentEvents.wasm",
        "name": "System.Net.ServerSentEvents.qz4vs2ziox.wasm",
        "hash": "sha256-+kDLKYxW2VvU0zUkv2tJtNsAUI82g/OkeeIJyGmKnZ0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 13392,
        "virtualPath": "System.ObjectModel.wasm",
        "name": "System.ObjectModel.3uog0y00ob.wasm",
        "hash": "sha256-u6nJ9XLZMppYwWmtKvAckEOLgwL1byCre/+UHUVDDb4=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 72272,
        "virtualPath": "System.Private.Uri.wasm",
        "name": "System.Private.Uri.1mf4di92es.wasm",
        "hash": "sha256-Ce1RQRyqQC0uU/W+AFpt9IJaXvC8h6OHja86SUOwIlc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 41552,
        "virtualPath": "System.Private.Xml.Linq.wasm",
        "name": "System.Private.Xml.Linq.y2jgqfk8fz.wasm",
        "hash": "sha256-mvpfXBF5SE5nwKKoP1OFEFguYpFJtxV7F0YiDFGgjxw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 571984,
        "virtualPath": "System.Private.Xml.wasm",
        "name": "System.Private.Xml.ofx62smnr6.wasm",
        "hash": "sha256-PL/34XNR4A+UNg6XmBxbLCKrnX0KGTRDIGPml8veDOE=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 4688,
        "virtualPath": "System.Runtime.InteropServices.wasm",
        "name": "System.Runtime.InteropServices.q63bbpwz43.wasm",
        "hash": "sha256-HmyPjwkaP3SZ8fiTFwuNMqqP82IfhtR6B1tJ3a7p53k=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 111184,
        "virtualPath": "System.Runtime.Numerics.wasm",
        "name": "System.Runtime.Numerics.8un90st9uh.wasm",
        "hash": "sha256-8OBnGbpODb9nspMCFscUVtWp3Ofi8dgZ7BLO4UBB+BQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 12880,
        "virtualPath": "System.Runtime.wasm",
        "name": "System.Runtime.zp8a4nil3g.wasm",
        "hash": "sha256-p+ofvLuYoAQi0QrUHSwx57PCY9IvvuCyHR6ifX+vKJo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 23120,
        "virtualPath": "System.Security.Cryptography.wasm",
        "name": "System.Security.Cryptography.ncpwlyysfh.wasm",
        "hash": "sha256-V2XNI0eivBFpULoh9Lz7AZ8dJPYLnYH4dew70wlhlHk=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 30800,
        "virtualPath": "System.Text.Encodings.Web.wasm",
        "name": "System.Text.Encodings.Web.s86mu1xhms.wasm",
        "hash": "sha256-HJtUvWHpjZlbgYPOJdhlerHp+jrhaYosPaseoPw8gQI=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 512080,
        "virtualPath": "System.Text.Json.wasm",
        "name": "System.Text.Json.b36mvm3fqc.wasm",
        "hash": "sha256-qbCOQ5cY9XjeVbmgBONWk8T7UlsA55iUXA2otI5rSkk=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 266320,
        "virtualPath": "System.Text.RegularExpressions.wasm",
        "name": "System.Text.RegularExpressions.aeuuma1jlw.wasm",
        "hash": "sha256-nvwIUSZqlf7E6T21cfXICd+cYQEH7dwqVE1Xh++Wh5Y=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 34896,
        "virtualPath": "System.Threading.Channels.wasm",
        "name": "System.Threading.Channels.7tuqr33lam.wasm",
        "hash": "sha256-e3WByUa/A9QIphl7NwSFgD62ydSObn00I6BiRKF4/xw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 4688,
        "virtualPath": "System.Threading.wasm",
        "name": "System.Threading.xk9x8pmyjh.wasm",
        "hash": "sha256-wZrlQz+lKwJ9aj6n+z2sHO1o4bOQH41sAXxA1eVFatM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 4176,
        "virtualPath": "System.Xml.Linq.wasm",
        "name": "System.Xml.Linq.6jrwceho2h.wasm",
        "hash": "sha256-Yue7a3j8L0A300dI+FSbE9aWjzz0C7n1n3cYfwSb/as=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 4688,
        "virtualPath": "System.wasm",
        "name": "System.n1lgwvdeih.wasm",
        "hash": "sha256-deV0DUTbY0DlBTfQncbI/Sg+Eb7dON2nXbyolKeyvTM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 5712,
        "virtualPath": "netstandard.wasm",
        "name": "netstandard.w845cdkt8i.wasm",
        "hash": "sha256-wATMmgGWKhRInyLKiZAzL/HrM3UTnkRtKLC7VdwmkKk=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 127568,
        "virtualPath": "Shiny.Blazor.Controls.Agents.wasm",
        "name": "Shiny.Blazor.Controls.Agents.wgndkw8jlg.wasm",
        "hash": "sha256-8PPk1/WqdlrWWKlztShBBNpwFpI4KNuBcqe7qg35df0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 23120,
        "virtualPath": "Shiny.Blazor.Controls.Analysis.wasm",
        "name": "Shiny.Blazor.Controls.Analysis.ka9u3peerh.wasm",
        "hash": "sha256-dC5K4WDEM/yPdBOR5dek21BjBrk3rDHHxnGmbMVafig=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 14928,
        "virtualPath": "Shiny.Blazor.Controls.Barcodes.wasm",
        "name": "Shiny.Blazor.Controls.Barcodes.at2r7d7019.wasm",
        "hash": "sha256-Ao7gdOTUZSjJjx4LhqJ135hxZ83YJrRl2i8pkREuUqc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 19024,
        "virtualPath": "Shiny.Blazor.Controls.Camera.Ai.wasm",
        "name": "Shiny.Blazor.Controls.Camera.Ai.b6z6b7gjsh.wasm",
        "hash": "sha256-beEWmfUQzf/pE0c+Ijw2F/wVUFDcnPx80PWsp9VWWW8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 114768,
        "virtualPath": "Shiny.Blazor.Controls.Camera.wasm",
        "name": "Shiny.Blazor.Controls.Camera.5yuf37z4qs.wasm",
        "hash": "sha256-kyZLr8ok/GysEGo/nlpuC48LbsjaLEaVxUFAHFgPc3k=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 61520,
        "virtualPath": "Shiny.Blazor.Controls.Diagram.wasm",
        "name": "Shiny.Blazor.Controls.Diagram.7sk1915myq.wasm",
        "hash": "sha256-dzzx9vdKBYZOUdNUzOBJOOkzTHGjBRpe025bYikpR78=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 2296912,
        "virtualPath": "Shiny.Blazor.Controls.wasm",
        "name": "Shiny.Blazor.Controls.nc5iije4bs.wasm",
        "hash": "sha256-l0lbsazCj+c2MS1ojXIAAeYEB77qYOqKJpVpiDVosV0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 23632,
        "virtualPath": "Shiny.Blazor.Controls.FloorPlan.wasm",
        "name": "Shiny.Blazor.Controls.FloorPlan.o6asuoag8b.wasm",
        "hash": "sha256-kAAzcA/1LLNfEeO/zz22c8HYrTbHZgsB7uuRZelEinI=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 37456,
        "virtualPath": "Shiny.Blazor.Controls.Gamepad.wasm",
        "name": "Shiny.Blazor.Controls.Gamepad.3mo4gh4h60.wasm",
        "hash": "sha256-m8mWUAnHYEFE7+3oNMxmhT0uPw0MPhRuvysFajQb9do=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 141904,
        "virtualPath": "Shiny.Blazor.Controls.Keyframe.wasm",
        "name": "Shiny.Blazor.Controls.Keyframe.jl6oe6mxpc.wasm",
        "hash": "sha256-mYKdWiMTF1PArCm/ro3xzfEvAer7PFHUZymen2q/HHk=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 22096,
        "virtualPath": "Shiny.Blazor.Controls.Markdown.wasm",
        "name": "Shiny.Blazor.Controls.Markdown.gf6cfcr583.wasm",
        "hash": "sha256-jLqqBpd8L79+5p+XW21KgUl2qrAavk0jB4HeY7yFsBY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 75344,
        "virtualPath": "Shiny.Blazor.Controls.MediaElement.wasm",
        "name": "Shiny.Blazor.Controls.MediaElement.pfepzq9g4p.wasm",
        "hash": "sha256-VVC7RJULLO8XP818DRf2E5VVYBtXvAbvYAOtnFfETWo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 8784,
        "virtualPath": "Shiny.Blazor.Controls.MermaidDiagrams.wasm",
        "name": "Shiny.Blazor.Controls.MermaidDiagrams.qw0guwxt6z.wasm",
        "hash": "sha256-mhYRlkaqjJZuP1KaGijqjcDIO85nEz3FPsa6jGBTzuk=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 1019984,
        "virtualPath": "Shiny.Blazor.Controls.Office.wasm",
        "name": "Shiny.Blazor.Controls.Office.hbs17ob8t3.wasm",
        "hash": "sha256-Y0P7sZVR4pSyg3CRDImoOSj24PX6wu/sb0XxGvdYWV8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 23120,
        "virtualPath": "Shiny.Blazor.Controls.SpeechAddins.wasm",
        "name": "Shiny.Blazor.Controls.SpeechAddins.ls581pzxw3.wasm",
        "hash": "sha256-VeQ6QDhzKholDZ2SORMM/NqEp5jeWyFpt8C8MKIHzVo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 221264,
        "virtualPath": "Shiny.Controls.AgentUI.Shared.wasm",
        "name": "Shiny.Controls.AgentUI.Shared.rgnivr6fz6.wasm",
        "hash": "sha256-tc1dIVbzYryhLxNV2tXJO04nboGHZQNyPuUhv1R3AVw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 32848,
        "virtualPath": "Shiny.Controls.Analysis.Shared.wasm",
        "name": "Shiny.Controls.Analysis.Shared.pfbnrefpjm.wasm",
        "hash": "sha256-W0N1NkXWHdXxBZrjL76+NameNbXpQ1n8U01tLfW00xo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 38480,
        "virtualPath": "Shiny.Controls.Camera.Shared.wasm",
        "name": "Shiny.Controls.Camera.Shared.9q4o8ui505.wasm",
        "hash": "sha256-8c3HjS3r6v93CLsF99x24hHPvCqlVbsu9j3R/pNJqro=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 117840,
        "virtualPath": "Shiny.Controls.Diagram.Shared.wasm",
        "name": "Shiny.Controls.Diagram.Shared.5yp83f7mbr.wasm",
        "hash": "sha256-XaQMZZ7o9sQzAQ066Y6XmfJWB8QDFTmvN+2cmMSg3z8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 64080,
        "virtualPath": "Shiny.Controls.FloorPlan.Shared.wasm",
        "name": "Shiny.Controls.FloorPlan.Shared.g69fg6g8g3.wasm",
        "hash": "sha256-yDvcDP0o38rt0vNmtekdaMr8vsYvqGrpqm/cEHZ98EY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 48208,
        "virtualPath": "Shiny.Controls.Gamepad.Shared.wasm",
        "name": "Shiny.Controls.Gamepad.Shared.4sfz67316a.wasm",
        "hash": "sha256-pOzGdxM9e0s1peXJwGcE+3NNAqzHO3HauWv3NFxbTUg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 72272,
        "virtualPath": "Shiny.Controls.Gantt.Shared.wasm",
        "name": "Shiny.Controls.Gantt.Shared.151sos49y3.wasm",
        "hash": "sha256-xXyfipfO4clq9VbWMxEbkP1fvfxIn5mwEGMZYSB35r4=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 12880,
        "virtualPath": "Shiny.Controls.Gauge.Shared.wasm",
        "name": "Shiny.Controls.Gauge.Shared.nrhrcwyouh.wasm",
        "hash": "sha256-s76T06CSlcIbnZ99F0ZmElucpYp1Q3CcT8dwqJE8IrU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 39504,
        "virtualPath": "Shiny.Controls.Keyboard.Shared.wasm",
        "name": "Shiny.Controls.Keyboard.Shared.s2g6fozur7.wasm",
        "hash": "sha256-5BXmsYn9IA4r0Qf4Y0PJAEksPayvk8JctTFQvSQ3XGk=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 21584,
        "virtualPath": "Shiny.Controls.Keyframe.Shared.wasm",
        "name": "Shiny.Controls.Keyframe.Shared.rdvl9h9fwm.wasm",
        "hash": "sha256-H28Akk7Q6cthQZcgfzPWrQ9AQbe01XUv+H4KBPT4Szk=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 12368,
        "virtualPath": "Shiny.Controls.MediaElement.Shared.wasm",
        "name": "Shiny.Controls.MediaElement.Shared.0g1z7fykrc.wasm",
        "hash": "sha256-EBU0Snmp0ztvMlEaIt4qZdjTJsU3dWHoBECBOt3G8AY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 152144,
        "virtualPath": "Shiny.Controls.MotionIcons.Shared.wasm",
        "name": "Shiny.Controls.MotionIcons.Shared.7pnduh9fw5.wasm",
        "hash": "sha256-O8tQypaDTwNpLbJ95GuwqONd8zbJgyKByd030uY63Sg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 2017872,
        "virtualPath": "Shiny.Controls.Office.Shared.wasm",
        "name": "Shiny.Controls.Office.Shared.xj0pg0cnyd.wasm",
        "hash": "sha256-86Dh3GfaFN6oj/EzvmYfshP6vb3jJHE0F79Q9mfEvcw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 215632,
        "virtualPath": "Shiny.Controls.Office.Skia.wasm",
        "name": "Shiny.Controls.Office.Skia.yz5epf3pln.wasm",
        "hash": "sha256-3tpc9cZRi8N4MzQHLK0yxy5AcroLW3K6yrT07YjHzEg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 31312,
        "virtualPath": "Shiny.Controls.RangePickers.Shared.wasm",
        "name": "Shiny.Controls.RangePickers.Shared.jds7zehxpe.wasm",
        "hash": "sha256-Z9aih9R/0R8vKZl+wlFynaElA6JjAcp6ooYQvL6DQJc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 2186832,
        "virtualPath": "Sample.Blazor.wasm",
        "name": "Sample.Blazor.tab5ppxzba.wasm",
        "hash": "sha256-dVVFNgRzG+p3Ws47GRl4w3zLh0D3Nr2HpOJPUZTdi4Q=",
        "cache": "force-cache"
      }
    ]
  },
  "debugLevel": 0,
  "globalizationMode": "sharded",
  "extensions": {
    "blazor": {}
  },
  "runtimeConfig": {
    "runtimeOptions": {
      "configProperties": {
        "Microsoft.AspNetCore.Components.Routing.RegexConstraintSupport": false,
        "Microsoft.Extensions.DependencyInjection.VerifyOpenGenericServiceTrimmability": true,
        "System.ComponentModel.DefaultValueAttribute.IsSupported": false,
        "System.ComponentModel.Design.IDesignerHost.IsSupported": false,
        "System.ComponentModel.TypeConverter.EnableUnsafeBinaryFormatterInDesigntimeLicenseContextSerialization": false,
        "System.ComponentModel.TypeDescriptor.IsComObjectDescriptorSupported": false,
        "System.Data.DataSet.XmlSerializationIsSupported": false,
        "System.Diagnostics.Debugger.IsSupported": false,
        "System.Diagnostics.Metrics.Meter.IsSupported": true,
        "System.Diagnostics.Tracing.EventSource.IsSupported": true,
        "System.GC.Server": true,
        "System.Globalization.Invariant": false,
        "System.TimeZoneInfo.Invariant": false,
        "System.Linq.Enumerable.IsSizeOptimized": true,
        "System.Net.Http.EnableActivityPropagation": true,
        "System.Net.Http.WasmEnableStreamingResponse": true,
        "System.Net.SocketsHttpHandler.Http3Support": false,
        "System.Reflection.Metadata.MetadataUpdater.IsSupported": false,
        "System.Resources.ResourceManager.AllowCustomResourceTypes": false,
        "System.Resources.UseSystemResourceKeys": true,
        "System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported": true,
        "System.Runtime.InteropServices.BuiltInComInterop.IsSupported": false,
        "System.Runtime.InteropServices.EnableConsumingManagedCodeFromNativeHosting": false,
        "System.Runtime.InteropServices.EnableCppCLIHostActivation": false,
        "System.Runtime.InteropServices.Marshalling.EnableGeneratedComInterfaceComImportInterop": false,
        "System.Runtime.Serialization.EnableUnsafeBinaryFormatterSerialization": false,
        "System.StartupHookProvider.IsSupported": false,
        "System.Text.Encoding.EnableUnsafeUTF7Encoding": false,
        "System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault": true,
        "System.Threading.Thread.EnableAutoreleasePool": false,
        "Microsoft.AspNetCore.Components.Endpoints.NavigationManager.DisableThrowNavigationException": false,
        "System.Diagnostics.StackTrace.IsLineNumberSupported": false,
        "System.Runtime.CompilerServices.RuntimeFeature.IsMultithreadingSupported": false
      }
    }
  }
}/*json-end*/);export{po as default,mo as dotnet,go as exit};
