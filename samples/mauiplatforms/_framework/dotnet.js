//! Licensed to the .NET Foundation under one or more agreements.
//! The .NET Foundation licenses this file to you under the MIT license.

const e=()=>(async()=>{try{return new WebAssembly.Module(Uint8Array.from(atob("AGFzbQEAAAABBAFgAAADAgEAChABDgACaR9AAQMAAAsACxoL"),e=>e.codePointAt(0))),!0}catch(e){return!1}})(),o=async()=>WebAssembly.validate(new Uint8Array([0,97,115,109,1,0,0,0,1,5,1,96,0,1,123,3,2,1,0,10,15,1,13,0,65,1,253,15,65,2,253,15,253,128,2,11])),t=async()=>WebAssembly.validate(new Uint8Array([0,97,115,109,1,0,0,0,1,5,1,96,0,1,123,3,2,1,0,10,10,1,8,0,65,0,253,15,253,98,11])),n=Symbol.for("wasm promise_control");function r(e,o){let t=null;const r=new Promise(function(n,r){t={isDone:!1,promise:null,resolve:o=>{t.isDone||(t.isDone=!0,n(o),e&&e())},reject:e=>{t.isDone||(t.isDone=!0,r(e),o&&o())}}});t.promise=r;const s=r;return s[n]=t,{promise:s,promise_control:t}}function s(e){return e[n]}function i(e){e&&function(e){return void 0!==e[n]}(e)||We(!1,"Promise is not controllable")}const a="__mono_message__",l=["debug","log","trace","warn","info","error"],c="MONO_WASM: ";let d,u,f,m,g,p;function h(e){m=e}function b(e){if(ke.diagnosticTracing){const o="function"==typeof e?e():e;console.debug(c+o)}}function w(e,...o){console.info(c+e,...o)}function y(e,...o){console.info(e,...o)}function v(e,...o){console.warn(c+e,...o)}function _(e,...o){if(o&&o.length>0&&o[0]&&"object"==typeof o[0]){if(o[0].silent)return;if(o[0].toString)return void console.error(c+e,o[0].toString())}console.error(c+e,...o)}function A(e,o,t){return function(...n){try{let r=n[0];if(void 0===r)r="undefined";else if(null===r)r="null";else if("function"==typeof r)r=r.toString();else if("string"!=typeof r)try{r=JSON.stringify(r)}catch(e){r=r.toString()}o(t?JSON.stringify({method:e,payload:r,arguments:n.slice(1)}):[e+r,...n.slice(1)])}catch(e){f.error(`proxyConsole failed: ${e}`)}}}function x(e,o,t){u=o,m=e,f={...o};const n=`${t}/console`.replace("https://","wss://").replace("http://","ws://");d=new WebSocket(n),d.addEventListener("error",E),d.addEventListener("close",j),function(){for(const e of l)u[e]=A(`console.${e}`,R,!0)}()}function T(e){let o=30;const t=()=>{d?0==d.bufferedAmount||0==o?(e&&y(e),function(){for(const e of l)u[e]=A(`console.${e}`,f.log,!1)}(),d.removeEventListener("error",E),d.removeEventListener("close",j),d.close(1e3,e),d=void 0):(o--,globalThis.setTimeout(t,100)):e&&f&&f.log(e)};t()}function R(e){d&&d.readyState===WebSocket.OPEN?d.send(e):f.log(e)}function E(e){f.error(`[${m}] proxy console websocket error: ${e}`,e)}function j(e){f.debug(`[${m}] proxy console websocket closed: ${e}`,e)}function D(){ke.preferredIcuAsset=C(ke.config);let e="invariant"==ke.config.globalizationMode;if(!e)if(ke.preferredIcuAsset)ke.diagnosticTracing&&b("ICU data archive(s) available, disabling invariant mode");else{if("custom"===ke.config.globalizationMode||"all"===ke.config.globalizationMode||"sharded"===ke.config.globalizationMode){const e="invariant globalization mode is inactive and no ICU data archives are available";throw _(`ERROR: ${e}`),new Error(e)}ke.diagnosticTracing&&b("ICU data archive(s) not available, using invariant globalization mode"),e=!0,ke.preferredIcuAsset=null}const o="DOTNET_SYSTEM_GLOBALIZATION_INVARIANT",t=ke.config.environmentVariables;if(void 0===t[o]&&e&&(t[o]="1"),void 0===t.TZ)try{const e=Intl.DateTimeFormat().resolvedOptions().timeZone||null;e&&(t.TZ=e)}catch(e){w("failed to detect timezone, will fallback to UTC")}}function C(e){var o;if((null===(o=e.resources)||void 0===o?void 0:o.icu)&&"invariant"!=e.globalizationMode){const o=e.applicationCulture||(Me?globalThis.navigator&&globalThis.navigator.languages&&globalThis.navigator.languages[0]:Intl.DateTimeFormat().resolvedOptions().locale);e.applicationCulture||(e.applicationCulture=o);const t=e.resources.icu;let n=null;if("custom"===e.globalizationMode){if(t.length>=1)return t[0].name}else o&&"all"!==e.globalizationMode?"sharded"===e.globalizationMode&&(n=function(e){const o=e.split("-")[0];return"en"===o||["fr","fr-FR","it","it-IT","de","de-DE","es","es-ES"].includes(e)?"icudt_EFIGS.dat":["zh","ko","ja"].includes(o)?"icudt_CJK.dat":"icudt_no_CJK.dat"}(o)):n="icudt.dat";if(n)for(let e=0;e<t.length;e++){const o=t[e];if(o.virtualPath===n)return o.name}}return e.globalizationMode="invariant",null}(new Date).valueOf();const M=class{constructor(e){this.url=e}toString(){return this.url}};async function S(e){if(Se&&"function"!=typeof globalThis.atob){const e="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";globalThis.atob=o=>{const t=String(o).replace(/=+$/,"");let n="";for(let o=0,r=0,s=0;s<t.length;s++){const i=e.indexOf(t.charAt(s));-1!==i&&(r=o%4?64*r+i:i,o++%4&&(n+=String.fromCharCode(255&r>>(-2*o&6))))}return n}}if(Ee){const e=await import(/*! webpackIgnore: true */"process"),o=14;if(e.versions.node.split(".")[0]<o)throw new Error(`NodeJS at '${e.execPath}' has too low version '${e.versions.node}', please use at least ${o}.`)}const o=/*! webpackIgnore: true */import.meta.url,t=o.indexOf("?");var n;if(t>0&&(ke.modulesUniqueQuery=o.substring(t)),ke.scriptUrl=o.replace(/\\/g,"/").replace(/[?#].*/,""),ke.scriptDirectory=(n=ke.scriptUrl).slice(0,n.lastIndexOf("/"))+"/",ke.locateFile=e=>"URL"in globalThis&&globalThis.URL!==M?new URL(e,ke.scriptDirectory).toString():I(e)?e:ke.scriptDirectory+e,ke.fetch_like=U,ke.out=console.log,ke.err=console.error,ke.onDownloadResourceProgress=e.onDownloadResourceProgress,Me&&globalThis.navigator){const e=globalThis.navigator,o=e.userAgentData&&e.userAgentData.brands;o&&o.length>0?ke.isChromium=o.some(e=>"Google Chrome"===e.brand||"Microsoft Edge"===e.brand||"Chromium"===e.brand):e.userAgent&&(ke.isChromium=e.userAgent.includes("Chrome"),ke.isFirefox=e.userAgent.includes("Firefox"))}void 0===globalThis.URL&&(globalThis.URL=M)}async function U(e,o){try{const t="function"==typeof globalThis.fetch;if(Ee){const n=e.startsWith("file://");if(!n&&t)return globalThis.fetch(e,o||{credentials:"same-origin"});g||(p=await import(/*! webpackIgnore: true */"url"),g=await import(/*! webpackIgnore: true */"fs")),n&&(e=p.fileURLToPath(e));const r=await g.promises.readFile(e);return{ok:!0,headers:{length:0,get:()=>null},url:e,arrayBuffer:()=>r,json:()=>JSON.parse(r),text:()=>{throw new Error("NotImplementedException")}}}if(t)return globalThis.fetch(e,o||{credentials:"same-origin"});if("function"==typeof read)return{ok:!0,url:e,headers:{length:0,get:()=>null},arrayBuffer:()=>new Uint8Array(read(e,"binary")),json:()=>JSON.parse(read(e,"utf8")),text:()=>read(e,"utf8")}}catch(o){return{ok:!1,url:e,status:500,headers:{length:0,get:()=>null},statusText:"ERR28: "+o,arrayBuffer:()=>{throw o},json:()=>{throw o},text:()=>{throw o}}}throw new Error("No fetch implementation available")}const P=/^[a-zA-Z][a-zA-Z\d+\-.]*?:\/\//,k=/[a-zA-Z]:[\\/]/;function I(e){return Ee||Se?e.startsWith("/")||e.startsWith("\\")||-1!==e.indexOf("///")||k.test(e):P.test(e)}let O,$=0;const L=[],N=[],z=new Map,F={"js-module-runtime":!0,"js-module-dotnet":!0,"js-module-native":!0,"js-module-diagnostics":!0},W={...F,"js-module-library-initializer":!0},V={...F,dotnetwasm:!0,heap:!0,manifest:!0},B={...W,manifest:!0},J={...W,dotnetwasm:!0},H={dotnetwasm:!0,symbols:!0},Q={...W,dotnetwasm:!0,symbols:!0},q={symbols:!0};function G(e){return!("icu"==e.behavior&&e.name!=ke.preferredIcuAsset)}function Z(e,o,t){null!=o||(o=[]),We(1==o.length,`Expect to have one ${t} asset in resources`);const n=o[0];return n.behavior=t,K(n),e.push(n),n}function K(e){V[e.behavior]&&z.set(e.behavior,e)}function X(e){We(V[e],`Unknown single asset behavior ${e}`);const o=z.get(e);if(o&&!o.resolvedUrl)if(o.resolvedUrl=ke.locateFile(o.name),F[o.behavior]){const e=me(o);e?("string"!=typeof e&&We(!1,"loadBootResource response for 'dotnetjs' type should be a URL string"),o.resolvedUrl=e):o.resolvedUrl=le(o.resolvedUrl,o.behavior)}else if("dotnetwasm"!==o.behavior)throw new Error(`Unknown single asset behavior ${e}`);return o}function Y(e){const o=X(e);return We(o,`Single asset for ${e} not found`),o}let ee=!1;async function oe(){if(!ee){ee=!0,ke.diagnosticTracing&&b("mono_download_assets");try{const e=[],o=[],t=(e,o)=>{!Q[e.behavior]&&G(e)&&ke.expected_instantiated_assets_count++,!J[e.behavior]&&G(e)&&(ke.expected_downloaded_assets_count++,o.push(se(e)))};for(const o of L)t(o,e);for(const e of N)t(e,o);ke.allDownloadsQueued.promise_control.resolve(),Promise.all([...e,...o]).then(()=>{ke.allDownloadsFinished.promise_control.resolve()}).catch(e=>{throw ke.err("Error in mono_download_assets: "+e),Xe(1,e),e}),await ke.runtimeModuleLoaded.promise;const n=async e=>{const o=await e;if(H[o.behavior])return"symbols"===o.behavior&&(await Pe.instantiate_symbols_asset(o),ge(o)),void++ke.actual_downloaded_assets_count;if(o.buffer){if(!Q[o.behavior]){o.buffer&&"object"==typeof o.buffer||We(!1,"asset buffer must be array-like or buffer-like or promise of these"),"string"!=typeof o.resolvedUrl&&We(!1,"resolvedUrl must be string");const e=o.resolvedUrl,t=await o.buffer,n=new Uint8Array(t);ge(o),await Pe.beforeOnRuntimeInitialized.promise,await Pe.afterInstantiateWasm.promise,Pe.instantiate_asset(o,e,n)}}else o.isOptional||We(!1,"Expected asset to have the downloaded buffer"),!J[o.behavior]&&G(o)&&ke.expected_downloaded_assets_count--,!Q[o.behavior]&&G(o)&&ke.expected_instantiated_assets_count--},r=[],s=[];for(const o of e)r.push(n(o));for(const e of o)s.push(n(e));Promise.all(r).then(()=>{Ce||Pe.coreAssetsInMemory.promise_control.resolve()}).catch(e=>{throw ke.err("Error in mono_download_assets: "+e),Xe(1,e),e}),Promise.all(s).then(async()=>{Ce||(await Pe.coreAssetsInMemory.promise,Pe.allAssetsInMemory.promise_control.resolve())}).catch(e=>{throw ke.err("Error in mono_download_assets: "+e),Xe(1,e),e})}catch(e){throw ke.err("Error in mono_download_assets: "+e),e}}}let te=!1;function ne(){if(te)return;te=!0;const e=ke.config,o=[];if(e.assets)for(const o of e.assets)"object"!=typeof o&&We(!1,`asset must be object, it was ${typeof o} : ${o}`),"string"!=typeof o.behavior&&We(!1,"asset behavior must be known string"),"string"!=typeof o.name&&We(!1,"asset name must be string"),o.resolvedUrl&&"string"!=typeof o.resolvedUrl&&We(!1,"asset resolvedUrl could be string"),o.hash&&"string"!=typeof o.hash&&We(!1,"asset resolvedUrl could be string"),o.pendingDownload&&"object"!=typeof o.pendingDownload&&We(!1,"asset pendingDownload could be object"),o.isCore?L.push(o):N.push(o),K(o);else if(e.resources){const t=e.resources;t.wasmNative||We(!1,"resources.wasmNative must be defined"),t.jsModuleNative||We(!1,"resources.jsModuleNative must be defined"),t.jsModuleRuntime||We(!1,"resources.jsModuleRuntime must be defined"),Z(N,t.wasmNative,"dotnetwasm"),Z(o,t.jsModuleNative,"js-module-native"),Z(o,t.jsModuleRuntime,"js-module-runtime"),t.jsModuleDiagnostics&&Z(o,t.jsModuleDiagnostics,"js-module-diagnostics");const n=(e,o,t)=>{const n=e;n.behavior=o,t?(n.isCore=!0,L.push(n)):N.push(n)};if(t.coreAssembly)for(let e=0;e<t.coreAssembly.length;e++)n(t.coreAssembly[e],"assembly",!0);if(t.assembly)for(let e=0;e<t.assembly.length;e++)n(t.assembly[e],"assembly",!t.coreAssembly);if(0!=e.debugLevel&&ke.isDebuggingSupported()){if(t.corePdb)for(let e=0;e<t.corePdb.length;e++)n(t.corePdb[e],"pdb",!0);if(t.pdb)for(let e=0;e<t.pdb.length;e++)n(t.pdb[e],"pdb",!t.corePdb)}if(e.loadAllSatelliteResources&&t.satelliteResources)for(const e in t.satelliteResources)for(let o=0;o<t.satelliteResources[e].length;o++){const r=t.satelliteResources[e][o];r.culture=e,n(r,"resource",!t.coreAssembly)}if(t.coreVfs)for(let e=0;e<t.coreVfs.length;e++)n(t.coreVfs[e],"vfs",!0);if(t.vfs)for(let e=0;e<t.vfs.length;e++)n(t.vfs[e],"vfs",!t.coreVfs);const r=C(e);if(r&&t.icu)for(let e=0;e<t.icu.length;e++){const o=t.icu[e];o.name===r&&n(o,"icu",!1)}if(t.wasmSymbols)for(let e=0;e<t.wasmSymbols.length;e++)n(t.wasmSymbols[e],"symbols",!1)}if(e.appsettings)for(let o=0;o<e.appsettings.length;o++){const t=e.appsettings[o],n=pe(t);"appsettings.json"!==n&&n!==`appsettings.${e.applicationEnvironment}.json`||N.push({name:t,behavior:"vfs",cache:"no-cache",useCredentials:!0})}e.assets=[...L,...N,...o]}async function re(e){const o=await se(e);return await o.pendingDownloadInternal.response,o.buffer}async function se(e){try{return await ie(e)}catch(o){if(!ke.enableDownloadRetry)throw o;if(Se||Ee)throw o;if(e.pendingDownload&&e.pendingDownloadInternal==e.pendingDownload)throw o;if(e.resolvedUrl&&-1!=e.resolvedUrl.indexOf("file://"))throw o;if(o&&404==o.status)throw o;e.pendingDownloadInternal=void 0,await ke.allDownloadsQueued.promise;try{return ke.diagnosticTracing&&b(`Retrying download '${e.name}'`),await ie(e)}catch(o){return e.pendingDownloadInternal=void 0,await new Promise(e=>globalThis.setTimeout(e,100)),ke.diagnosticTracing&&b(`Retrying download (2) '${e.name}' after delay`),await ie(e)}}}async function ie(e){for(;O;)await O.promise;try{++$,$==ke.maxParallelDownloads&&(ke.diagnosticTracing&&b("Throttling further parallel downloads"),O=r());const o=await async function(e){if(e.pendingDownload&&(e.pendingDownloadInternal=e.pendingDownload),e.pendingDownloadInternal&&e.pendingDownloadInternal.response)return e.pendingDownloadInternal.response;if(e.buffer){const o=await e.buffer;return e.resolvedUrl||(e.resolvedUrl="undefined://"+e.name),e.pendingDownloadInternal={url:e.resolvedUrl,name:e.name,response:Promise.resolve({ok:!0,arrayBuffer:()=>o,json:()=>JSON.parse(new TextDecoder("utf-8").decode(o)),text:()=>new TextDecoder("utf-8").decode(o),headers:{get:()=>{}}})},e.pendingDownloadInternal.response}const o=e.loadRemote&&ke.config.remoteSources?ke.config.remoteSources:[""];let t;for(let n of o){n=n.trim(),"./"===n&&(n="");const o=ae(e,n);e.name===o?ke.diagnosticTracing&&b(`Attempting to download '${o}'`):ke.diagnosticTracing&&b(`Attempting to download '${o}' for ${e.name}`);try{e.resolvedUrl=o;const n=ue(e);if(e.pendingDownloadInternal=n,t=await n.response,!t||!t.ok)continue;return t}catch(e){t||(t={ok:!1,url:o,status:0,statusText:""+e});continue}}const n=e.isOptional||e.name.match(/\.pdb$/)&&ke.config.ignorePdbLoadErrors;if(t||We(!1,`Response undefined ${e.name}`),!n){const o=new Error(`download '${t.url}' for ${e.name} failed ${t.status} ${t.statusText}`);throw o.status=t.status,o}w(`optional download '${t.url}' for ${e.name} failed ${t.status} ${t.statusText}`)}(e);return o?(H[e.behavior]||(e.buffer=await o.arrayBuffer(),++ke.actual_downloaded_assets_count),e):e}finally{if(--$,O&&$==ke.maxParallelDownloads-1){ke.diagnosticTracing&&b("Resuming more parallel downloads");const e=O;O=void 0,e.promise_control.resolve()}}}function ae(e,o){let t;return null==o&&We(!1,`sourcePrefix must be provided for ${e.name}`),e.resolvedUrl?t=e.resolvedUrl:(t=""===o?"assembly"===e.behavior||"pdb"===e.behavior?e.name:"resource"===e.behavior&&e.culture&&""!==e.culture?`${e.culture}/${e.name}`:e.name:o+e.name,t=le(ke.locateFile(t),e.behavior)),t&&"string"==typeof t||We(!1,"attemptUrl need to be path or url string"),t}function le(e,o){return ke.modulesUniqueQuery&&B[o]&&(e+=ke.modulesUniqueQuery),e}let ce=0;const de=new Set;function ue(e){try{e.resolvedUrl||We(!1,"Request's resolvedUrl must be set");const o=function(e){let o=e.resolvedUrl;if(ke.loadBootResource){const t=me(e);if(t instanceof Promise)return t;"string"==typeof t&&(o=t)}const t={};return e.cache?t.cache=e.cache:ke.config.disableNoCacheFetch||(t.cache="no-cache"),e.useCredentials?t.credentials="include":!ke.config.disableIntegrityCheck&&e.hash&&(t.integrity=e.hash),ke.fetch_like(o,t)}(e),t={name:e.name,url:e.resolvedUrl,response:o};return de.add(e.name),t.response.then(()=>{"assembly"==e.behavior&&ke.loadedAssemblies.push(e.name),ce++,ke.onDownloadResourceProgress&&ke.onDownloadResourceProgress(ce,de.size)}),t}catch(o){const t={ok:!1,url:e.resolvedUrl,status:500,statusText:"ERR29: "+o,arrayBuffer:()=>{throw o},json:()=>{throw o}};return{name:e.name,url:e.resolvedUrl,response:Promise.resolve(t)}}}const fe={resource:"assembly",assembly:"assembly",pdb:"pdb",icu:"globalization",vfs:"configuration",manifest:"manifest",dotnetwasm:"dotnetwasm","js-module-dotnet":"dotnetjs","js-module-native":"dotnetjs","js-module-runtime":"dotnetjs"};function me(e){var o;if(ke.loadBootResource){const t=null!==(o=e.hash)&&void 0!==o?o:"",n=e.resolvedUrl,r=fe[e.behavior];if(r){const o=ke.loadBootResource(r,e.name,n,t,e.behavior);return"string"==typeof o?function(e){return"string"!=typeof e&&We(!1,"url must be a string"),!I(e)&&0!==e.indexOf("./")&&0!==e.indexOf("../")&&globalThis.URL&&globalThis.document&&globalThis.document.baseURI&&(e=new URL(e,globalThis.document.baseURI).toString()),e}(o):o}}}function ge(e){e.pendingDownloadInternal=null,e.pendingDownload=null,e.buffer=null,e.moduleExports=null}function pe(e){let o=e.lastIndexOf("/");return o>=0&&o++,e.substring(o)}async function he(e){e&&await Promise.all((null!=e?e:[]).map(e=>async function(e){try{const o=e.name;if(!e.moduleExports){const t=le(ke.locateFile(o),"js-module-library-initializer");ke.diagnosticTracing&&b(`Attempting to import '${t}' for ${e}`),e.moduleExports=await import(/*! webpackIgnore: true */t)}ke.libraryInitializers.push({scriptName:o,exports:e.moduleExports})}catch(o){v(`Failed to import library initializer '${e}': ${o}`)}}(e)))}async function be(e,o){if(!ke.libraryInitializers)return;const t=[];for(let n=0;n<ke.libraryInitializers.length;n++){const r=ke.libraryInitializers[n];r.exports[e]&&t.push(we(r.scriptName,e,()=>r.exports[e](...o)))}await Promise.all(t)}async function we(e,o,t){try{await t()}catch(t){throw v(`Failed to invoke '${o}' on library initializer '${e}': ${t}`),Xe(1,t),t}}function ye(e,o){if(e===o)return e;const t={...o};return void 0!==t.assets&&t.assets!==e.assets&&(t.assets=[...e.assets||[],...t.assets||[]]),void 0!==t.resources&&(t.resources=_e(e.resources||{assembly:[],jsModuleNative:[],jsModuleRuntime:[],wasmNative:[]},t.resources)),void 0!==t.environmentVariables&&(t.environmentVariables={...e.environmentVariables||{},...t.environmentVariables||{}}),void 0!==t.runtimeOptions&&t.runtimeOptions!==e.runtimeOptions&&(t.runtimeOptions=[...e.runtimeOptions||[],...t.runtimeOptions||[]]),Object.assign(e,t)}function ve(e,o){if(e===o)return e;const t={...o};return t.config&&(e.config||(e.config={}),t.config=ye(e.config,t.config)),Object.assign(e,t)}function _e(e,o){if(e===o)return e;const t={...o};return void 0!==t.coreAssembly&&(t.coreAssembly=[...e.coreAssembly||[],...t.coreAssembly||[]]),void 0!==t.assembly&&(t.assembly=[...e.assembly||[],...t.assembly||[]]),void 0!==t.lazyAssembly&&(t.lazyAssembly=[...e.lazyAssembly||[],...t.lazyAssembly||[]]),void 0!==t.corePdb&&(t.corePdb=[...e.corePdb||[],...t.corePdb||[]]),void 0!==t.pdb&&(t.pdb=[...e.pdb||[],...t.pdb||[]]),void 0!==t.jsModuleNative&&(t.jsModuleNative=[...e.jsModuleNative||[],...t.jsModuleNative||[]]),void 0!==t.jsModuleDiagnostics&&(t.jsModuleDiagnostics=[...e.jsModuleDiagnostics||[],...t.jsModuleDiagnostics||[]]),void 0!==t.jsModuleRuntime&&(t.jsModuleRuntime=[...e.jsModuleRuntime||[],...t.jsModuleRuntime||[]]),void 0!==t.wasmSymbols&&(t.wasmSymbols=[...e.wasmSymbols||[],...t.wasmSymbols||[]]),void 0!==t.wasmNative&&(t.wasmNative=[...e.wasmNative||[],...t.wasmNative||[]]),void 0!==t.icu&&(t.icu=[...e.icu||[],...t.icu||[]]),void 0!==t.satelliteResources&&(t.satelliteResources=function(e,o){if(e===o)return e;for(const t in o)e[t]=[...e[t]||[],...o[t]||[]];return e}(e.satelliteResources||{},t.satelliteResources||{})),void 0!==t.modulesAfterConfigLoaded&&(t.modulesAfterConfigLoaded=[...e.modulesAfterConfigLoaded||[],...t.modulesAfterConfigLoaded||[]]),void 0!==t.modulesAfterRuntimeReady&&(t.modulesAfterRuntimeReady=[...e.modulesAfterRuntimeReady||[],...t.modulesAfterRuntimeReady||[]]),void 0!==t.extensions&&(t.extensions={...e.extensions||{},...t.extensions||{}}),void 0!==t.vfs&&(t.vfs=[...e.vfs||[],...t.vfs||[]]),Object.assign(e,t)}function Ae(){const e=ke.config;if(e.environmentVariables=e.environmentVariables||{},e.runtimeOptions=e.runtimeOptions||[],e.resources=e.resources||{assembly:[],jsModuleNative:[],jsModuleRuntime:[],wasmNative:[],vfs:[],satelliteResources:{}},e.assets){ke.diagnosticTracing&&b("config.assets is deprecated, use config.resources instead");for(const o of e.assets){const t={};switch(o.behavior){case"assembly":t.assembly=[o];break;case"pdb":t.pdb=[o];break;case"resource":t.satelliteResources={},t.satelliteResources[o.culture]=[o];break;case"icu":t.icu=[o];break;case"symbols":t.wasmSymbols=[o];break;case"vfs":t.vfs=[o];break;case"dotnetwasm":t.wasmNative=[o];break;case"js-module-runtime":t.jsModuleRuntime=[o];break;case"js-module-native":t.jsModuleNative=[o];break;case"js-module-diagnostics":t.jsModuleDiagnostics=[o];break;case"js-module-dotnet":break;default:throw new Error(`Unexpected behavior ${o.behavior} of asset ${o.name}`)}_e(e.resources,t)}}e.debugLevel,void 0===e.virtualWorkingDirectory&&(e.virtualWorkingDirectory=Ue),e.applicationEnvironment||(e.applicationEnvironment="Production"),e.applicationCulture&&(e.environmentVariables.LANG=`${e.applicationCulture}.UTF-8`),Pe.diagnosticTracing=ke.diagnosticTracing=!!e.diagnosticTracing,Pe.waitForDebugger=e.waitForDebugger,ke.maxParallelDownloads=e.maxParallelDownloads||ke.maxParallelDownloads,ke.enableDownloadRetry=void 0!==e.enableDownloadRetry?e.enableDownloadRetry:ke.enableDownloadRetry}let xe=!1;async function Te(e){var o;if(xe)await ke.afterConfigLoaded.promise;else try{if(xe=!0,Ae(),await he(null===(o=ke.config.resources)||void 0===o?void 0:o.modulesAfterConfigLoaded),await be("onRuntimeConfigLoaded",[ke.config]),e.onConfigLoaded)try{await e.onConfigLoaded(ke.config,Oe),Ae()}catch(e){throw _("onConfigLoaded() failed",e),e}Ae(),ke.afterConfigLoaded.promise_control.resolve(ke.config)}catch(o){const t=`Failed to initialize config ${o} ${null==o?void 0:o.stack}`;throw ke.config=e.config=Object.assign(ke.config,{message:t,error:o,isError:!0}),Xe(1,new Error(t)),o}}function Re(){return!!globalThis.navigator&&(ke.isChromium||ke.isFirefox)}"function"==typeof importScripts&&(globalThis.dotnetSidecar=!0);const Ee="object"==typeof process&&"object"==typeof process.versions&&"string"==typeof process.versions.node,je="function"==typeof importScripts,De=je&&"undefined"!=typeof dotnetSidecar,Ce=je&&!De,Me="object"==typeof window||je&&!Ee,Se=!Me&&!Ee,Ue="/";let Pe={},ke={},Ie={},Oe={},$e={},Le=!1;const Ne={},ze={config:Ne},Fe={mono:{},binding:{},internal:$e,module:ze,loaderHelpers:ke,runtimeHelpers:Pe,diagnosticHelpers:Ie,api:Oe};function We(e,o){if(e)return;const t="Assert failed: "+("function"==typeof o?o():o),n=new Error(t);_(t,n),Pe.nativeAbort(n)}function Ve(){return void 0!==ke.exitCode}function Be(){return Pe.runtimeReady&&!Ve()}function Je(){Ve()&&We(!1,`.NET runtime already exited with ${ke.exitCode} ${ke.exitReason}. You can use dotnet.runMain() which doesn't exit the runtime.`),Pe.runtimeReady||We(!1,".NET runtime didn't start yet. Please call dotnet.create() first.")}function He(){Me&&(globalThis.addEventListener("unhandledrejection",eo),globalThis.addEventListener("error",oo))}let Qe,qe;function Ge(){Qe=ze.onAbort,qe=ze.onExit,ze.onAbort=Ke,ze.onExit=Ze}function Ze(e){qe&&qe(e),Xe(e,ke.exitReason)}function Ke(e){Qe&&Qe(e||ke.exitReason),Xe(1,e||ke.exitReason)}function Xe(e,o){var t;const n=o&&"object"==typeof o;e=n&&"number"==typeof o.status?o.status:void 0===e?-1:e;const r=n&&"string"==typeof o.message?o.message:""+o;(o=n?o:Pe.ExitStatus?function(e,o){const t=new Pe.ExitStatus(e);return t.message=o,t.toString=()=>o,t}(e,r):new Error("Exit with code "+e+" "+r)).status=e,o.message||(o.message=r);const s=""+(o.stack||(new Error).stack);try{Object.defineProperty(o,"stack",{get:()=>s})}catch(e){}const i=!!o.silent;if(o.silent=!0,Ve())ke.diagnosticTracing&&b("mono_exit called after exit");else{try{ze.onAbort==Ke&&(ze.onAbort=Qe),ze.onExit==Ze&&(ze.onExit=qe),Me&&(globalThis.removeEventListener("unhandledrejection",eo),globalThis.removeEventListener("error",oo)),Pe.runtimeReady?(Pe.jiterpreter_dump_stats&&Pe.jiterpreter_dump_stats(!1),0===e&&(null===(t=ke.config)||void 0===t?void 0:t.interopCleanupOnExit)&&Pe.forceDisposeProxies(!0,!0)):(ke.diagnosticTracing&&b(`abort_startup, reason: ${o}`),function(e){ke.allDownloadsQueued.promise_control.reject(e),ke.allDownloadsFinished.promise_control.reject(e),ke.afterConfigLoaded.promise_control.reject(e),ke.wasmCompilePromise.promise_control.reject(e),ke.runtimeModuleLoaded.promise_control.reject(e),Pe.dotnetReady&&(Pe.dotnetReady.promise_control.reject(e),Pe.afterInstantiateWasm.promise_control.reject(e),Pe.afterPreRun.promise_control.reject(e),Pe.beforeOnRuntimeInitialized.promise_control.reject(e),Pe.afterOnRuntimeInitialized.promise_control.reject(e),Pe.afterPostRun.promise_control.reject(e))}(o))}catch(e){v("mono_exit A failed",e)}try{i||(function(e,o){if(0!==e&&o){const e=Pe.ExitStatus&&o instanceof Pe.ExitStatus?b:_;"string"==typeof o?e(o):(void 0===o.stack&&(o.stack=(new Error).stack+""),o.message?e(Pe.stringify_as_error_with_stack?Pe.stringify_as_error_with_stack(o.message+"\n"+o.stack):o.message+"\n"+o.stack):e(JSON.stringify(o)))}!Ce&&ke.config&&(ke.config.logExitCode?ke.config.forwardConsole?T("WASM EXIT "+e):y("WASM EXIT "+e):ke.config.forwardConsole&&T())}(e,o),function(e){if(Me&&!Ce&&ke.config&&ke.config.appendElementOnExit&&document){const o=document.createElement("label");o.id="tests_done",0!==e&&(o.style.background="red"),o.innerHTML=""+e,document.body.appendChild(o)}}(e))}catch(e){v("mono_exit B failed",e)}ke.exitCode=e,ke.exitReason||(ke.exitReason=o),!Ce&&Pe.runtimeReady&&ze.runtimeKeepalivePop()}if(ke.config&&ke.config.asyncFlushOnExit&&0===e)throw(async()=>{try{await async function(){if(Ee)try{const e=await import(/*! webpackIgnore: true */"process"),o=e=>new Promise((o,t)=>{e.on("error",t),e.end("","utf8",o)}),t=o(e.stderr),n=o(e.stdout);let r;const s=new Promise(e=>{r=setTimeout(()=>e("timeout"),1e3)});await Promise.race([Promise.all([n,t]),s]),clearTimeout(r)}catch(e){_(`flushing std* streams failed: ${e}`)}}()}finally{Ye(e,o)}})(),o;Ye(e,o)}function Ye(e,o){if(Pe.runtimeReady&&Pe.nativeExit)try{Pe.nativeExit(e)}catch(e){!Pe.ExitStatus||e instanceof Pe.ExitStatus||v("set_exit_code_and_quit_now failed: "+e.toString())}if(0!==e||!Me)throw Ee?process.exit(e):Pe.quit&&Pe.quit(e,o),o}function eo(e){to(e,e.reason,"rejection")}function oo(e){to(e,e.error,"error")}function to(e,o,t){e.preventDefault();try{o||(o=new Error("Unhandled "+t)),void 0===o.stack&&(o.stack=(new Error).stack),o.stack=o.stack+"",o.silent||(_("Unhandled error:",o),Xe(1,o))}catch(e){}}!function(n){if(Le)throw new Error("Loader module already loaded");Le=!0,Pe=n.runtimeHelpers,ke=n.loaderHelpers,Ie=n.diagnosticHelpers,Oe=n.api,$e=n.internal,Object.assign(Oe,{INTERNAL:$e,invokeLibraryInitializers:be}),Object.assign(n.module,{config:ye(Ne,{environmentVariables:{}})});const a={mono_wasm_bindings_is_ready:!1,config:n.module.config,diagnosticTracing:!1,nativeAbort:e=>{throw e||new Error("abort")},nativeExit:e=>{throw new Error("exit:"+e)}},l={gitHash:"297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f",config:n.module.config,diagnosticTracing:!1,maxParallelDownloads:16,enableDownloadRetry:!0,_loaded_files:[],loadedFiles:[],loadedAssemblies:[],libraryInitializers:[],workerNextNumber:1,actual_downloaded_assets_count:0,actual_instantiated_assets_count:0,expected_downloaded_assets_count:0,expected_instantiated_assets_count:0,afterConfigLoaded:r(),allDownloadsQueued:r(),allDownloadsFinished:r(),wasmCompilePromise:r(),runtimeModuleLoaded:r(),loadingWorkers:r(),is_exited:Ve,is_runtime_running:Be,assert_runtime_running:Je,mono_exit:Xe,createPromiseController:r,getPromiseController:s,assertIsControllablePromise:i,mono_download_assets:oe,resolve_single_asset_path:Y,setup_proxy_console:x,set_thread_prefix:h,installUnhandledErrorHandler:He,retrieve_asset_download:re,invokeLibraryInitializers:be,isDebuggingSupported:Re,exceptionsFinal:e,simd:t,relaxedSimd:o};Object.assign(Pe,a),Object.assign(ke,l)}(Fe);let no,ro,so,io=!1,ao=!1;async function lo(e){if(!ao){if(ao=!0,Me&&ke.config.forwardConsole&&void 0!==globalThis.WebSocket&&x("main",globalThis.console,globalThis.location.origin),ze||We(!1,"Null moduleConfig"),ke.config||We(!1,"Null moduleConfig.config"),"function"==typeof e){const o=e(Fe.api);if(o.ready)throw new Error("Module.ready couldn't be redefined.");Object.assign(ze,o),ve(ze,o)}else{if("object"!=typeof e)throw new Error("Can't use moduleFactory callback of createDotnetRuntime function.");ve(ze,e)}await S(ze)}}async function co(e){return await lo(e),ke.config.exitOnUnhandledError&&He(),Ge(),async function(){var e;await Te(ze),ne();const o=uo();(async function(){try{const e=Y("dotnetwasm");await se(e),e&&e.pendingDownloadInternal&&e.pendingDownloadInternal.response||We(!1,"Can't load dotnet.native.wasm");const o=await e.pendingDownloadInternal.response,t=o.headers&&o.headers.get?o.headers.get("Content-Type"):void 0;let n;if("function"==typeof WebAssembly.compileStreaming&&"application/wasm"===t)n=await WebAssembly.compileStreaming(o);else{Me&&"application/wasm"!==t&&v('WebAssembly resource does not have the expected content type "application/wasm", so falling back to slower ArrayBuffer instantiation.');const e=await o.arrayBuffer();ke.diagnosticTracing&&b("instantiate_wasm_module buffered"),n=Se?await Promise.resolve(new WebAssembly.Module(e)):await WebAssembly.compile(e)}e.pendingDownloadInternal=null,e.pendingDownload=null,e.buffer=null,e.moduleExports=null,ke.wasmCompilePromise.promise_control.resolve(n)}catch(e){ke.wasmCompilePromise.promise_control.reject(e)}})(),setTimeout(async()=>{try{D(),await oe()}catch(e){Xe(1,e)}},0);const t=await Promise.all(o);return await fo(t),await Pe.dotnetReady.promise,await he(null===(e=ke.config.resources)||void 0===e?void 0:e.modulesAfterRuntimeReady),await be("onRuntimeReady",[Fe.api]),Oe}()}function uo(){const e=Y("js-module-runtime"),o=Y("js-module-native");if(no&&ro)return[no,ro,so];"object"==typeof e.moduleExports?no=e.moduleExports:(ke.diagnosticTracing&&b(`Attempting to import '${e.resolvedUrl}' for ${e.name}`),no=import(/*! webpackIgnore: true */e.resolvedUrl)),"object"==typeof o.moduleExports?ro=o.moduleExports:(ke.diagnosticTracing&&b(`Attempting to import '${o.resolvedUrl}' for ${o.name}`),ro=import(/*! webpackIgnore: true */o.resolvedUrl));const t=X("js-module-diagnostics");return t&&("object"==typeof t.moduleExports?so=t.moduleExports:(ke.diagnosticTracing&&b(`Attempting to import '${t.resolvedUrl}' for ${t.name}`),so=import(/*! webpackIgnore: true */t.resolvedUrl))),[no,ro,so]}async function fo(e){const{initializeExports:o,initializeReplacements:t,configureRuntimeStartup:n,configureEmscriptenStartup:r,configureWorkerStartup:s,setRuntimeGlobals:i,passEmscriptenInternals:a}=e[0],{default:l}=e[1],c=e[2];i(Fe),o(Fe),c&&c.setRuntimeGlobals(Fe),await n(ze),ke.runtimeModuleLoaded.promise_control.resolve(),l(()=>(Object.assign(ze,{__dotnet_runtime:{initializeReplacements:t,configureEmscriptenStartup:r,configureWorkerStartup:s,passEmscriptenInternals:a}}),ze)).catch(e=>{if(e.message&&e.message.toLowerCase().includes("out of memory"))throw new Error(".NET runtime has failed to start, because too much memory was requested. Please decrease the memory by adjusting EmccMaximumHeapSize.");throw e})}Ce&&async function(){(function(){const e=new MessageChannel,o=e.port1,t=e.port2;o.addEventListener("message",e=>{!function(e){const o=JSON.parse(e.config),t=JSON.parse(e.monoThreadInfo);ze.config=o,ze.wasmModule=e.wasmModule,ze.wasmMemory=e.wasmMemory,ze.handlers=e.handlers,io?ke.diagnosticTracing&&b("mono config already received"):(ye(ke.config,o),Pe.monoThreadInfo=t,Ae(),ke.diagnosticTracing&&b("mono config received"),io=!0,ke.afterConfigLoaded.promise_control.resolve(ke.config),Me&&o.forwardConsole&&void 0!==globalThis.WebSocket&&ke.setup_proxy_console("worker-idle",console,globalThis.location.origin))}(e.data),o.close(),t.close()},{once:!0}),o.start(),self.postMessage({[a]:{monoCmd:"preload",port:t}},[t])})(),await ke.afterConfigLoaded.promise,function(){const e=ke.config;e.assets||We(!1,"config.assets must be defined");for(const o of e.assets)K(o),q[o.behavior]&&N.push(o)}();const e=uo(),o=await Promise.all(e);return globalThis.name="em-pthread",await fo(o),ke.config.exitOnUnhandledError&&He(),Ge(),Me&&ke.config.forwardConsole&&void 0!==globalThis.WebSocket&&x("main",globalThis.console,globalThis.location.origin),await S(ze),await oe(),self.dispatchEvent(new MessageEvent("message",{data:{cmd:1,handlers:ze.handlers,wasmMemory:ze.wasmMemory,wasmModule:ze.wasmModule}})),ze}().catch(e=>Xe(1,e));const mo=new class{withModuleConfig(e){try{return ve(ze,e),this}catch(e){throw Xe(1,e),e}}withInterpreterPgo(e,o){try{return ye(Ne,{interpreterPgo:e,interpreterPgoSaveDelay:o}),Ne.runtimeOptions?Ne.runtimeOptions.push("--interp-pgo-recording"):Ne.runtimeOptions=["--interp-pgo-recording"],this}catch(e){throw Xe(1,e),e}}withConfig(e){try{return ye(Ne,e),this}catch(e){throw Xe(1,e),e}}withConfigSrc(e){return this}withVirtualWorkingDirectory(e){try{return e&&"string"==typeof e||We(!1,"must be directory path"),ye(Ne,{virtualWorkingDirectory:e}),this}catch(e){throw Xe(1,e),e}}withEnvironmentVariable(e,o){try{const t={};return t[e]=o,ye(Ne,{environmentVariables:t}),this}catch(e){throw Xe(1,e),e}}withEnvironmentVariables(e){try{return e&&"object"==typeof e||We(!1,"must be dictionary object"),ye(Ne,{environmentVariables:e}),this}catch(e){throw Xe(1,e),e}}withDiagnosticTracing(e){try{return"boolean"!=typeof e&&We(!1,"must be boolean"),ye(Ne,{diagnosticTracing:e}),this}catch(e){throw Xe(1,e),e}}withDebugging(e){try{return null!=e&&"number"==typeof e||We(!1,"must be number"),ye(Ne,{debugLevel:e}),this}catch(e){throw Xe(1,e),e}}withApplicationArguments(...e){try{return e&&Array.isArray(e)||We(!1,"must be array of strings"),ye(Ne,{applicationArguments:e}),this}catch(e){throw Xe(1,e),e}}withRuntimeOptions(e){try{return e&&Array.isArray(e)||We(!1,"must be array of strings"),Ne.runtimeOptions?Ne.runtimeOptions.push(...e):Ne.runtimeOptions=e,this}catch(e){throw Xe(1,e),e}}withMainAssembly(e){try{return ye(Ne,{mainAssemblyName:e}),this}catch(e){throw Xe(1,e),e}}withApplicationArgumentsFromQuery(){try{if(!globalThis.window)throw new Error("Missing window to the query parameters from");if(void 0===globalThis.URLSearchParams)throw new Error("URLSearchParams is supported");const e=new URLSearchParams(globalThis.window.location.search).getAll("arg");return this.withApplicationArguments(...e)}catch(e){throw Xe(1,e),e}}withApplicationEnvironment(e){try{return ye(Ne,{applicationEnvironment:e}),this}catch(e){throw Xe(1,e),e}}withApplicationCulture(e){try{return ye(Ne,{applicationCulture:e}),this}catch(e){throw Xe(1,e),e}}withResourceLoader(e){try{return ke.loadBootResource=e,this}catch(e){throw Xe(1,e),e}}async download(){try{await async function(){lo(ze),await Te(ze),ne(),D(),oe(),await ke.allDownloadsFinished.promise}()}catch(e){throw Xe(1,e),e}}async create(){try{return this.instance||(this.instance=await async function(){return await co(ze),Fe.api}()),this.instance}catch(e){throw Xe(1,e),e}}run(){return this.runMainAndExit()}async runMainAndExit(){try{return ze.config||We(!1,"Null moduleConfig.config"),this.instance||await this.create(),this.instance.runMainAndExit()}catch(e){throw Xe(1,e),e}}async runMain(){try{return ze.config||We(!1,"Null moduleConfig.config"),this.instance||await this.create(),this.instance.runMain()}catch(e){throw Xe(1,e),e}}},go=Xe,po=co;Se||"function"==typeof globalThis.URL||We(!1,"This browser/engine doesn't support URL API. Please use a modern version."),"function"!=typeof globalThis.BigInt64Array&&We(!1,"This browser/engine doesn't support BigInt64Array API. Please use a modern version. See also https://learn.microsoft.com/aspnet/core/blazor/supported-platforms"),globalThis.performance&&"function"==typeof globalThis.performance.now||We(!1,"This browser/engine doesn't support performance.now. Please use a modern version."),Se||globalThis.crypto&&"object"==typeof globalThis.crypto.subtle||We(!1,"This engine doesn't support crypto.subtle. Please use a modern version."),Se||globalThis.crypto&&"function"==typeof globalThis.crypto.getRandomValues||We(!1,"This engine doesn't support crypto.getRandomValues. Please use a modern version."),Ee&&"function"!=typeof process.exit&&We(!1,"This engine doesn't support process.exit. Please use a modern version."),mo.withConfig(/*json-start*/{
  "mainAssemblyName": "SampleWeb",
  "resources": {
    "hash": "sha256-asFbHW+2paZoQwN8CYRlaZ7C3EUh6C/J3RVLqc+7JnU=",
    "jsModuleNative": [
      {
        "name": "dotnet.native.r3e2m7cips.js"
      }
    ],
    "jsModuleRuntime": [
      {
        "name": "dotnet.runtime.uyfhwbfd13.js"
      }
    ],
    "wasmNative": [
      {
        "name": "dotnet.native.rnuhuis39a.wasm",
        "hash": "sha256-d5t++VflA3p65zgX4O4DpF4otf/sTpU6MfKwUnafgSg=",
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
        "payloadSize": 506448,
        "virtualPath": "AGUI.Abstractions.wasm",
        "name": "AGUI.Abstractions.fj2d5nznps.wasm",
        "hash": "sha256-5eBxQgp0QT+TN45Y2Gk0TCu9ItL/B8sIvZoW+LAnSFM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 11344,
        "virtualPath": "AGUI.Client.wasm",
        "name": "AGUI.Client.dygpm7hsla.wasm",
        "hash": "sha256-FYR8sDkl65NxS2CkTHgbted7t+8dLP1apg+gHrNA5TQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 11344,
        "virtualPath": "AGUI.Formatting.wasm",
        "name": "AGUI.Formatting.hjdxer3q8d.wasm",
        "hash": "sha256-M3P2U/yUeqz0q0EpDbsOrzZSxu5FzGyKsyO+Ak0TisU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 47184,
        "virtualPath": "AGUI.Server.wasm",
        "name": "AGUI.Server.2up41xx4kt.wasm",
        "hash": "sha256-yjB+rlrCLkAzbgi1y9FA6hU6XJcCW2FKNyQ68XaG32g=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 34896,
        "virtualPath": "CommunityToolkit.Mvvm.wasm",
        "name": "CommunityToolkit.Mvvm.gk36c1vr1p.wasm",
        "hash": "sha256-kDfbYvEytYMugurxnA/yn6O342k3YnyIajCurFSVpE4=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 5733456,
        "virtualPath": "DocumentFormat.OpenXml.wasm",
        "name": "DocumentFormat.OpenXml.0upj0mr93u.wasm",
        "hash": "sha256-eO4VI6tVRLeINoPv8Ap+bluxPNWHbcuIkf2iLiboqC0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 286288,
        "virtualPath": "DocumentFormat.OpenXml.Framework.wasm",
        "name": "DocumentFormat.OpenXml.Framework.1qhk9deb01.wasm",
        "hash": "sha256-uTNzpVyezp9b+vBJxL2Ih/M0eGsWtz6pd2NxCyvlvtY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 27216,
        "virtualPath": "ExcelNumberFormat.wasm",
        "name": "ExcelNumberFormat.a20cnrn29d.wasm",
        "hash": "sha256-rsHGDdklfCaksSdhNSQX21u1TZLOGIn75Oa56zQsKB0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 27728,
        "virtualPath": "HarfBuzzSharp.wasm",
        "name": "HarfBuzzSharp.drzjjdygcq.wasm",
        "hash": "sha256-N124Z68oq52HJGo22ZmVU2IINxSRg65YBA15V+3udn0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 301648,
        "virtualPath": "Markdig.wasm",
        "name": "Markdig.ucs82nrf7g.wasm",
        "hash": "sha256-clAOd01opJWnOVxB4KhcjX+d31qy6YyX59t8zsk78y0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 63056,
        "virtualPath": "Microsoft.Extensions.AI.wasm",
        "name": "Microsoft.Extensions.AI.dm6hszh3tp.wasm",
        "hash": "sha256-xRM6pp5LMNEcmgDSUA7GsrvO451BlSf+1T2dK3dtGdw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 494672,
        "virtualPath": "Microsoft.Extensions.AI.Abstractions.wasm",
        "name": "Microsoft.Extensions.AI.Abstractions.nyvh8jfpe5.wasm",
        "hash": "sha256-8d/TAJbVRHvGz3LCaqOQSDmBgMKV79beRZWHsxWRoIM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 92240,
        "virtualPath": "Microsoft.Extensions.AI.OpenAI.wasm",
        "name": "Microsoft.Extensions.AI.OpenAI.y1ox9ftok3.wasm",
        "hash": "sha256-Bg0p1OrHfzYA59RsZJeKFHAasPYlpPbrKje8RDwSnpw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 14928,
        "virtualPath": "Microsoft.Extensions.Configuration.wasm",
        "name": "Microsoft.Extensions.Configuration.kizfsr1yim.wasm",
        "hash": "sha256-jNlVXPVmH/9ouzvWQZZsH6L0JMQO8hTWIKZAoYaj1Bs=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 54352,
        "virtualPath": "Microsoft.Extensions.DependencyInjection.wasm",
        "name": "Microsoft.Extensions.DependencyInjection.nmg8fis04q.wasm",
        "hash": "sha256-0UJ4ACLnZ/bcrWnT1qaKRaakq+1R5T9J32uP80EDQEM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 1205328,
        "virtualPath": "Microsoft.Maui.Controls.wasm",
        "name": "Microsoft.Maui.Controls.0tgznh74ea.wasm",
        "hash": "sha256-1Ao0yj8hmA8Fl4fTtTbGziKvCWve/d8Kqlyfc5GGl24=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 34896,
        "virtualPath": "Microsoft.Maui.Controls.Maps.wasm",
        "name": "Microsoft.Maui.Controls.Maps.eapjqzwpdx.wasm",
        "hash": "sha256-OvNbFtBeaj36qACzXmNlibKoW749Wpuh9tyPb+QE+po=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 41552,
        "virtualPath": "Microsoft.Maui.Controls.Xaml.wasm",
        "name": "Microsoft.Maui.Controls.Xaml.bfjn8w10oj.wasm",
        "hash": "sha256-F1r1hXgywjhpjJwEgQmeAAwr5j7tyiHtOW4S9sdcsyc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 328272,
        "virtualPath": "Microsoft.Maui.wasm",
        "name": "Microsoft.Maui.640xwttxnm.wasm",
        "hash": "sha256-Kr31oifHGJym+lyDIwWzeb1KeOdJy+NH4hJRNkdAzsI=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 67152,
        "virtualPath": "Microsoft.Maui.Essentials.wasm",
        "name": "Microsoft.Maui.Essentials.giv5mqbred.wasm",
        "hash": "sha256-yBxlL1394Xs4lIBLARBgd37S+dogk1C7r6f86LVsHyU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 87120,
        "virtualPath": "Microsoft.Maui.Graphics.wasm",
        "name": "Microsoft.Maui.Graphics.qhqmvh14ud.wasm",
        "hash": "sha256-Yl3GGLFX0vPV8jZMgjyTquuek0bVljwv6bQsZSCHb7g=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 28752,
        "virtualPath": "Microsoft.Maui.Graphics.Skia.wasm",
        "name": "Microsoft.Maui.Graphics.Skia.tf7w4rpyww.wasm",
        "hash": "sha256-qc15UVLl1AdRKI9xn3eJgAS+LSU+sSXATmgPEwpeWlk=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 17488,
        "virtualPath": "Microsoft.Maui.Maps.wasm",
        "name": "Microsoft.Maui.Maps.7m0yz8096x.wasm",
        "hash": "sha256-YWUH26DeV83Ahlt1kqDjsIeetWWny1I+jvLuZ7VSAEE=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 2068560,
        "virtualPath": "OpenAI.wasm",
        "name": "OpenAI.u5bmvvb68s.wasm",
        "hash": "sha256-Am03CkAGKt96/cbNVvT+NRd8f08kNH0cJZCVQataqnQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 224336,
        "virtualPath": "Shiny.Controls.AgentUI.Shared.wasm",
        "name": "Shiny.Controls.AgentUI.Shared.3rvp3bcmrl.wasm",
        "hash": "sha256-AWSee9w7BJvVs97WYbSM8tprJs7BFy4wNfwfoAC/uMI=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 9296,
        "virtualPath": "Shiny.Controls.Analysis.Shared.wasm",
        "name": "Shiny.Controls.Analysis.Shared.siq42xl8xi.wasm",
        "hash": "sha256-vOoi+bln+3aB5MhXuhsYi5fPMSu2tegWu+WhJbahSfw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 36944,
        "virtualPath": "Shiny.Controls.Camera.Shared.wasm",
        "name": "Shiny.Controls.Camera.Shared.xnlylm09t2.wasm",
        "hash": "sha256-09Athv4BtYrso7jZPhNWKuQU0ySt3B1ACQ9yX71Mdpg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 80464,
        "virtualPath": "Shiny.Controls.Diagram.Shared.wasm",
        "name": "Shiny.Controls.Diagram.Shared.vmls5fhpx3.wasm",
        "hash": "sha256-h22VTE/+1OJjXn1j0QfsPSeFvaelAMrRPQwrFD1ZrtA=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 64592,
        "virtualPath": "Shiny.Controls.FloorPlan.Shared.wasm",
        "name": "Shiny.Controls.FloorPlan.Shared.vscyupdkbd.wasm",
        "hash": "sha256-sdh8ZJlVwXGEIJOjTqxNx2QsW7P30OCbxMirS+PwnYE=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 46672,
        "virtualPath": "Shiny.Controls.Gamepad.Shared.wasm",
        "name": "Shiny.Controls.Gamepad.Shared.b6lygbbtg2.wasm",
        "hash": "sha256-s6tyJwikMMEWSqnU3vOfv0/9Iv7H9YXGGph/3F5Dc5M=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 71760,
        "virtualPath": "Shiny.Controls.Gantt.Shared.wasm",
        "name": "Shiny.Controls.Gantt.Shared.htgkz9crux.wasm",
        "hash": "sha256-2yaZTAwlfH/OPTkeeucfOJ5S3OnTBYzpIXn5sakp0F0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 15952,
        "virtualPath": "Shiny.Controls.Gauge.Shared.wasm",
        "name": "Shiny.Controls.Gauge.Shared.p1f447bzjg.wasm",
        "hash": "sha256-LZW/w5qcDZ0DgZyC7INMoQxmvOEWJjWzHureioeeWDg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 47696,
        "virtualPath": "Shiny.Controls.Keyboard.Shared.wasm",
        "name": "Shiny.Controls.Keyboard.Shared.xcr9h39ngh.wasm",
        "hash": "sha256-wd9txLClGXgy/H5Pyadv6XvPGbW1I+p507auTg4VuHw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 55888,
        "virtualPath": "Shiny.Controls.Keyframe.Shared.wasm",
        "name": "Shiny.Controls.Keyframe.Shared.2j2sqyshby.wasm",
        "hash": "sha256-zh3T1EDFWLwcxntnXE1ohAhp+3Ub0+xAXP7NkVYXMEs=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 11856,
        "virtualPath": "Shiny.Controls.MediaElement.Shared.wasm",
        "name": "Shiny.Controls.MediaElement.Shared.w1rvp6r6kz.wasm",
        "hash": "sha256-tFsj0pKmmOUp7mXax6uRiri3NIt0mQeLr6xY4WLRrI8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 151120,
        "virtualPath": "Shiny.Controls.MotionIcons.Shared.wasm",
        "name": "Shiny.Controls.MotionIcons.Shared.jdgf0krs8k.wasm",
        "hash": "sha256-WX9yovaiFH+ZK+Lf56fKodj+yIkGsZOWjZSf354+Z3U=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 2022480,
        "virtualPath": "Shiny.Controls.Office.Shared.wasm",
        "name": "Shiny.Controls.Office.Shared.bn0xeuczxz.wasm",
        "hash": "sha256-efg9uLwHaqeBL3muEAxnFDZQJM5jxMZKkEhiMmES6zI=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 208976,
        "virtualPath": "Shiny.Controls.Office.Skia.wasm",
        "name": "Shiny.Controls.Office.Skia.z4e5t4pv2x.wasm",
        "hash": "sha256-LQwyRZV5Zk3WJzV+NAsjyZm9BuqRJWR+XN1oQyuQEus=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 31312,
        "virtualPath": "Shiny.Controls.RangePickers.Shared.wasm",
        "name": "Shiny.Controls.RangePickers.Shared.1vjavg2n66.wasm",
        "hash": "sha256-890vd8Ivni3w7fZyrbM4GslmHEzoAj4mPgQyJgpspVg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 26192,
        "virtualPath": "Shiny.Gamepad.wasm",
        "name": "Shiny.Gamepad.9ay83qpuxm.wasm",
        "hash": "sha256-bwVLifKmwIreJqT1L6YlcjzF/PWBuKsuEsGS+64hf3Q=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 2823760,
        "virtualPath": "Shiny.Maui.Controls.wasm",
        "name": "Shiny.Maui.Controls.sbzj310z9h.wasm",
        "hash": "sha256-mIDVA+2ZUfIH8apJIQEYKLddxkWcvwrgxvmMcuT9sDU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 143440,
        "virtualPath": "Shiny.Maui.Controls.Agents.wasm",
        "name": "Shiny.Maui.Controls.Agents.smneupzrp2.wasm",
        "hash": "sha256-3L6Z5vTIyeTCS+SU+gRta0rO2OqO/AxDo5TS0uVriKE=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 31312,
        "virtualPath": "Shiny.Maui.Controls.Analysis.wasm",
        "name": "Shiny.Maui.Controls.Analysis.v4412gp2p3.wasm",
        "hash": "sha256-L124pE0u+S1xLcmqAHdglUfxbI39ubSJjwz4he2YHPs=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 14928,
        "virtualPath": "Shiny.Maui.Controls.Barcodes.wasm",
        "name": "Shiny.Maui.Controls.Barcodes.ebgny5u0yy.wasm",
        "hash": "sha256-Wihb5pK8bpwcg31m6SJPo8NyncKotTvdJBkx6rRPjV8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 31824,
        "virtualPath": "Shiny.Maui.Controls.Camera.wasm",
        "name": "Shiny.Maui.Controls.Camera.n1dbo6dj96.wasm",
        "hash": "sha256-y5YyHIW4MeBeTgx11Uy/i64hfyWBEGwu8Wh+Al55BHo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 198224,
        "virtualPath": "Shiny.Maui.Controls.Desktop.wasm",
        "name": "Shiny.Maui.Controls.Desktop.yscksltnp1.wasm",
        "hash": "sha256-0h1FRNYAQEYbBbIFewCnODZl30Or/dKsjcJleBw8PGA=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 50768,
        "virtualPath": "Shiny.Maui.Controls.Diagram.wasm",
        "name": "Shiny.Maui.Controls.Diagram.raek77x3ty.wasm",
        "hash": "sha256-nccyaSLm5VbGx/oYslwevsxDiCHrJhNckFF83VBRP1M=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 18512,
        "virtualPath": "Shiny.Maui.Controls.FloorPlan.wasm",
        "name": "Shiny.Maui.Controls.FloorPlan.9kxbwvvo34.wasm",
        "hash": "sha256-qWqiJjKso7AmakPBuHChg7dKVcEDafdkn4XXZtxWgp4=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 29776,
        "virtualPath": "Shiny.Maui.Controls.Gamepad.wasm",
        "name": "Shiny.Maui.Controls.Gamepad.66lk0ud1a5.wasm",
        "hash": "sha256-0g9CocM0m2ixhzAZ90LPbEMP/c6v1HhK5Km5/RLTlv8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 57936,
        "virtualPath": "Shiny.Maui.Controls.Keyframe.wasm",
        "name": "Shiny.Maui.Controls.Keyframe.ztk3zget5j.wasm",
        "hash": "sha256-N+8+cWE7wCYmt2/QZoquxXjP4gWsxUv8hR9muQOdxpg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 40016,
        "virtualPath": "Shiny.Maui.Controls.Markdown.wasm",
        "name": "Shiny.Maui.Controls.Markdown.dbk2rvryt7.wasm",
        "hash": "sha256-WdrTBIvXewlqQKj1Cv+GnrHqub+pvdnTo7GhXEqWdpQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 70736,
        "virtualPath": "Shiny.Maui.Controls.MediaElement.wasm",
        "name": "Shiny.Maui.Controls.MediaElement.11w55is2gh.wasm",
        "hash": "sha256-ZR56hraBf+VgowyCSJORzdjAvwCvsAG53DeHcIojN0w=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 47184,
        "virtualPath": "Shiny.Maui.Controls.MermaidDiagrams.wasm",
        "name": "Shiny.Maui.Controls.MermaidDiagrams.rb9nfjzk2d.wasm",
        "hash": "sha256-91nN5z4eqfVmtm10uxqCT0jv1rXRQl1L3E+iAgcnDTc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 677456,
        "virtualPath": "Shiny.Maui.Controls.Office.wasm",
        "name": "Shiny.Maui.Controls.Office.16fcn3mfef.wasm",
        "hash": "sha256-N6V+0wNs1T3hdX+m9+FKZaJlDAsQOfaMFRYoh6gcQ9c=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 66640,
        "virtualPath": "Shiny.Maui.Controls.Themes.Aurora.wasm",
        "name": "Shiny.Maui.Controls.Themes.Aurora.3pjcs6hd24.wasm",
        "hash": "sha256-SU0OE1Mxm5atpeexSQ4MkcZNC05IKYPvoFDx3TcgSEY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 67152,
        "virtualPath": "Shiny.Maui.Controls.Themes.Material.wasm",
        "name": "Shiny.Maui.Controls.Themes.Material.eu8e52nq91.wasm",
        "hash": "sha256-un4WD8ZxnkjeN8JyTj0BUl9wsw25hYZxa6hNYGWpr0o=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 66640,
        "virtualPath": "Shiny.Maui.Controls.Themes.Ocean.wasm",
        "name": "Shiny.Maui.Controls.Themes.Ocean.gt1de7tle2.wasm",
        "hash": "sha256-dKQg2sjQaUAW59oPdPcOkaEYAQTbkOhpnqqXtYTgAWg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 66640,
        "virtualPath": "Shiny.Maui.Controls.Themes.Terminal.wasm",
        "name": "Shiny.Maui.Controls.Themes.Terminal.hbet0uot4o.wasm",
        "hash": "sha256-veXesQJnkddnSihn/U720QZBdIPTZ3u0l01RcmcBYs0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 146000,
        "virtualPath": "Shiny.Maui.Shell.wasm",
        "name": "Shiny.Maui.Shell.e2wtl7vpkl.wasm",
        "hash": "sha256-lih5apPrvpwq/ulhqt1HydoQAI6iWaennn70Zsv693Q=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 20048,
        "virtualPath": "Shiny.Maui.Shell.ShinyDialogs.wasm",
        "name": "Shiny.Maui.Shell.ShinyDialogs.scqernwdim.wasm",
        "hash": "sha256-7HO4ACBBlr436JqHUfmam6K8+c8C83F2q0TYSlBxZTc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 26192,
        "virtualPath": "Shiny.Maui.Shell.UxDiversDialogs.wasm",
        "name": "Shiny.Maui.Shell.UxDiversDialogs.kjuzvo4xmh.wasm",
        "hash": "sha256-oBuwo+GTxEeFF6l+xxLyo0NBO2mWFVl+/i1cBugCbbc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 120912,
        "virtualPath": "SkiaSharp.wasm",
        "name": "SkiaSharp.h8b1u7ye1o.wasm",
        "hash": "sha256-3xabwspp+rncolpYMI3r1o3ux4KP60iia+xSbljZmkw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 8272,
        "virtualPath": "SkiaSharp.HarfBuzz.wasm",
        "name": "SkiaSharp.HarfBuzz.325c98nhm6.wasm",
        "hash": "sha256-mx2fkOxxFDh7qkkbv/ozILs62tk2kAFnesFLEqgCh9Y=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 10832,
        "virtualPath": "SkiaSharp.Views.Maui.Controls.wasm",
        "name": "SkiaSharp.Views.Maui.Controls.cmzfayiy93.wasm",
        "hash": "sha256-FBR+jnxpUk89vWxNIWVHNZb54qpDjbAdRqB9Lo/ZZaM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 10832,
        "virtualPath": "SkiaSharp.Views.Maui.Core.wasm",
        "name": "SkiaSharp.Views.Maui.Core.1ksyppqksa.wasm",
        "hash": "sha256-791T3bIbzw3yAJy9Ik95Fy87u2ZjO0rZxTd3IzyXqOk=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 141904,
        "virtualPath": "System.ClientModel.wasm",
        "name": "System.ClientModel.jvh2v9uuyv.wasm",
        "hash": "sha256-/2k5cpN1dL1NU4D3DR83O7S5mCW+rV5IiJURcJbVOZQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 92752,
        "virtualPath": "System.IO.Packaging.wasm",
        "name": "System.IO.Packaging.zp8r87oo5k.wasm",
        "hash": "sha256-52jPZqGCr6QPj0J5xPgETxJMVY0/NdTcNkDFOw6+2xo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 11344,
        "virtualPath": "System.Memory.Data.wasm",
        "name": "System.Memory.Data.g4m5ziyn71.wasm",
        "hash": "sha256-wJVoBWyom1TTQOgdd+0rsCrUCmUiw0+ufxT08Tr/DFA=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 530512,
        "virtualPath": "UXDivers.Popups.Maui.wasm",
        "name": "UXDivers.Popups.Maui.1xb7qf02k5.wasm",
        "hash": "sha256-61G8lVOjruDRkztU8xiS1agdpQr02v9gvInvXSbvbgg=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 17488,
        "virtualPath": "UXDivers.Popups.wasm",
        "name": "UXDivers.Popups.52x3df1cnp.wasm",
        "hash": "sha256-HaO03pSRrrRUZVNO62trzS8qNwZNEZLkqiOHrY+/pC8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 178256,
        "virtualPath": "zxing.wasm",
        "name": "zxing.unv9r94pwd.wasm",
        "hash": "sha256-drjw5XCSnh6kqPII4/tHWR103/TL4dIay4EgxKFOOWo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 6224,
        "virtualPath": "Microsoft.Extensions.Configuration.Abstractions.wasm",
        "name": "Microsoft.Extensions.Configuration.Abstractions.diimxgi77k.wasm",
        "hash": "sha256-NegR5oqsyFFCLchv5LIneHqNQrknOVEMSAIvu4c8GcA=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 29264,
        "virtualPath": "Microsoft.Extensions.DependencyInjection.Abstractions.wasm",
        "name": "Microsoft.Extensions.DependencyInjection.Abstractions.vx9bcm88xa.wasm",
        "hash": "sha256-EyvJPG4cquUFHG3qzGRh0vGDolYhnCTEdXNT+61BzNI=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 6224,
        "virtualPath": "Microsoft.Extensions.Diagnostics.Abstractions.wasm",
        "name": "Microsoft.Extensions.Diagnostics.Abstractions.z4xyy0o4au.wasm",
        "hash": "sha256-Q770K76iTIcLsK2ceY7d15WokibO6R6Oe5ekvvBUwOM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 5200,
        "virtualPath": "Microsoft.Extensions.Hosting.Abstractions.wasm",
        "name": "Microsoft.Extensions.Hosting.Abstractions.msf1qm4fh1.wasm",
        "hash": "sha256-NnjcLy6zrFwEnpOkoghW6mO2Zxzb87zYhvThvp5izYY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 31824,
        "virtualPath": "Microsoft.Extensions.Logging.Abstractions.wasm",
        "name": "Microsoft.Extensions.Logging.Abstractions.shyfnq7z88.wasm",
        "hash": "sha256-oFSO6kfvsLOnuo9GKoZ9rZxIZXjfg8FHvvtZLU7GyUI=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 10320,
        "virtualPath": "Microsoft.Extensions.Primitives.wasm",
        "name": "Microsoft.Extensions.Primitives.5935d6mr61.wasm",
        "hash": "sha256-RztZ25L9JkKfznZffJvBl+VaVbEA3F4rAwCLRGYfyiY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 10320,
        "virtualPath": "System.Collections.Concurrent.wasm",
        "name": "System.Collections.Concurrent.t2kgwz6n7u.wasm",
        "hash": "sha256-W4qqtCNidZTnP3dkDkML2YsZKS1dJ/U2gKBElFHDraQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 59984,
        "virtualPath": "System.Collections.Immutable.wasm",
        "name": "System.Collections.Immutable.plwex281s8.wasm",
        "hash": "sha256-jWUghGU6pMM3TgSh8pDiqaBWcWFUV8FwasVRxjYlRdw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 13392,
        "virtualPath": "System.Collections.NonGeneric.wasm",
        "name": "System.Collections.NonGeneric.fmzsll5gq6.wasm",
        "hash": "sha256-qWPwhiXH+fvM8dayXWLaYP63C7gCLvBMTspYiSbAvgU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 12880,
        "virtualPath": "System.Collections.Specialized.wasm",
        "name": "System.Collections.Specialized.165fqg2xqz.wasm",
        "hash": "sha256-6cE51UWDdZQfo6He3oxsvvonVqexFpxhxuGGUvmcZdU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 65616,
        "virtualPath": "System.Collections.wasm",
        "name": "System.Collections.z97a82lhw1.wasm",
        "hash": "sha256-VyNcJwD5YA5HY1VJ1NLWWG0UD4GtpTySoeL2Cy6saOQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 17488,
        "virtualPath": "System.ComponentModel.Annotations.wasm",
        "name": "System.ComponentModel.Annotations.3piyweq9l0.wasm",
        "hash": "sha256-J4uOaz91CX1CJa6Mu9jDcRNTLqksRpIkFgw7+KcX2jw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 20048,
        "virtualPath": "System.ComponentModel.Primitives.wasm",
        "name": "System.ComponentModel.Primitives.g50fbclzr3.wasm",
        "hash": "sha256-fKalQcujmfqmQw2nSSSq+KEBUhdoW1tGtHQmiOHnYQ8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 158800,
        "virtualPath": "System.ComponentModel.TypeConverter.wasm",
        "name": "System.ComponentModel.TypeConverter.6p3ftfwe6s.wasm",
        "hash": "sha256-ehlxS/pTI+RWL1Z1WuA/PSZquWZu/bpa78unmqIxsKM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 5200,
        "virtualPath": "System.ComponentModel.wasm",
        "name": "System.ComponentModel.7647xamyzu.wasm",
        "hash": "sha256-IeaHuP16ZM78go2we+nOyXS8m9I5cAD5dvLSGQm6o1o=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 22096,
        "virtualPath": "System.Console.wasm",
        "name": "System.Console.4lyshefgdf.wasm",
        "hash": "sha256-6Miz+0yWsK3GyGqZo77MeJQimCRa4Qe6t4NhxROCst8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 52816,
        "virtualPath": "System.Diagnostics.DiagnosticSource.wasm",
        "name": "System.Diagnostics.DiagnosticSource.jj9914oq3o.wasm",
        "hash": "sha256-j8nJbBQpLYN3b4x6OeWwb+Hy1IH1gySD1Oi87U4AMGc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 19024,
        "virtualPath": "System.Diagnostics.TraceSource.wasm",
        "name": "System.Diagnostics.TraceSource.phc290dk0a.wasm",
        "hash": "sha256-Q9sOfBqFUNTiZ2Lydawas/cWLRSTrsUtDumC38ht2wM=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 16976,
        "virtualPath": "System.Drawing.Primitives.wasm",
        "name": "System.Drawing.Primitives.ccl4g2uhxj.wasm",
        "hash": "sha256-DL2VgozDIFRWMU79OmWSKxL+ZwouujWjEmks8X3X9cc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 4688,
        "virtualPath": "System.Drawing.wasm",
        "name": "System.Drawing.rvxe7d8mwj.wasm",
        "hash": "sha256-B17Wxs2OgSMCzZiQ8R2ifitb35U1VkZVi9weeo/+Iwo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 155728,
        "virtualPath": "System.IO.Compression.wasm",
        "name": "System.IO.Compression.1tj153r88r.wasm",
        "hash": "sha256-hdtN3RCXZf4Xx96oTPwvHaYcgvxdlxOpufykGfcPhgc=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 9296,
        "virtualPath": "System.IO.Pipelines.wasm",
        "name": "System.IO.Pipelines.2fyvwjemz5.wasm",
        "hash": "sha256-/mtY7B2UZwRlT66vKbwOFROa8rSmSA8mySeS2nyIdQ8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 101968,
        "virtualPath": "System.Linq.Expressions.wasm",
        "name": "System.Linq.Expressions.xzjfpg4pni.wasm",
        "hash": "sha256-A3SKL2JP4z77uBi7eo6miyf//WEOcHnA8ZjiO9Sqw8A=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 92240,
        "virtualPath": "System.Linq.wasm",
        "name": "System.Linq.hovnadfooh.wasm",
        "hash": "sha256-IY4fF4eNEdJTEdLcmIb/+UZkTRx3Gr3Um99uALpdQE0=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 17488,
        "virtualPath": "System.Memory.wasm",
        "name": "System.Memory.j7un2c2aag.wasm",
        "hash": "sha256-r4q6qYB5SVd592YgnABDDdTsrOQHnAPTrnh1dkPHzo8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 20560,
        "virtualPath": "System.Net.Http.Json.wasm",
        "name": "System.Net.Http.Json.38td4e5hxb.wasm",
        "hash": "sha256-zR6A45Ek7EiYKTh/d7ynzSC5Ps+xlyOZLoNsPrgF0J8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 183888,
        "virtualPath": "System.Net.Http.wasm",
        "name": "System.Net.Http.0vxbwpe2zo.wasm",
        "hash": "sha256-LAQptI9JKV4csBLccGL1TXSmRq04ptuQ6gqnYYe+PeI=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 10832,
        "virtualPath": "System.Net.Primitives.wasm",
        "name": "System.Net.Primitives.kg6hzqb24m.wasm",
        "hash": "sha256-DOpf8vmWqdbj8I4jr+4VaV/y9KCQcRnnG9R8S2fLy+8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 19536,
        "virtualPath": "System.Net.ServerSentEvents.wasm",
        "name": "System.Net.ServerSentEvents.prb7h9wfai.wasm",
        "hash": "sha256-VWyCOCgOGOssXP9WWvpSFSaFtr76RVeKUR71DhoOeKQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 20048,
        "virtualPath": "System.ObjectModel.wasm",
        "name": "System.ObjectModel.dviyt5bb7i.wasm",
        "hash": "sha256-CXWGfWba2f0gJyZ1ojLXzCNWg2SHZSz5l3GKXAVaKaI=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 76368,
        "virtualPath": "System.Private.Uri.wasm",
        "name": "System.Private.Uri.vp3vtzl07a.wasm",
        "hash": "sha256-beLC104P66PNI25A98UlEgUCMg+8sAFeQkYlq5HuJ+A=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 49232,
        "virtualPath": "System.Private.Xml.Linq.wasm",
        "name": "System.Private.Xml.Linq.05ixrattt9.wasm",
        "hash": "sha256-7LJmYpeuYTyW3YlfQuxMg8cGoo2wp8pVph++g8gaAY8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 733776,
        "virtualPath": "System.Private.Xml.wasm",
        "name": "System.Private.Xml.a7wiu39vwe.wasm",
        "hash": "sha256-enLIXORmYHGpuW0zAr5tYWiIDUPYq+TvDayCSLKRZYU=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 24656,
        "virtualPath": "System.Reflection.DispatchProxy.wasm",
        "name": "System.Reflection.DispatchProxy.cox3sidciz.wasm",
        "hash": "sha256-PMF8zAKG2lRwA+WO7OBxbuwsCG2OnJ2TaibQoA1LR7o=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 59984,
        "virtualPath": "System.Runtime.InteropServices.JavaScript.wasm",
        "name": "System.Runtime.InteropServices.JavaScript.gv5j1jtrpc.wasm",
        "hash": "sha256-hP5vMr+2HL6elGXL3ZisTfIyQKXHPxvf5CfuUtfuhf8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 115280,
        "virtualPath": "System.Runtime.Numerics.wasm",
        "name": "System.Runtime.Numerics.dwtcyu4vaj.wasm",
        "hash": "sha256-XbybAHXg42RnmSXpfk3ZarCuY3GFxuisQ844FiYRiOY=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 75344,
        "virtualPath": "System.Security.Cryptography.wasm",
        "name": "System.Security.Cryptography.j3kpaydwvf.wasm",
        "hash": "sha256-/xOTn/DWQugcz/CpPZpCbEID9nnQXaoq/Lj2CwtKK7I=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 30800,
        "virtualPath": "System.Text.Encodings.Web.wasm",
        "name": "System.Text.Encodings.Web.wmnh0d1ch6.wasm",
        "hash": "sha256-GApW4K08+P7MM2JuTZJJ5+DPq8Nr7tBpyVBJUPCUigA=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 570960,
        "virtualPath": "System.Text.Json.wasm",
        "name": "System.Text.Json.hh6s2dcmks.wasm",
        "hash": "sha256-Kxr8SEmNoXXmjt/XD9YMUDfxg7DKGJZnrjbXiJWFghQ=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 273488,
        "virtualPath": "System.Text.RegularExpressions.wasm",
        "name": "System.Text.RegularExpressions.398uywzczp.wasm",
        "hash": "sha256-R5fy//LDVEQSjc48E2xy/LiIoelJql7NKcrgNtdK69A=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 25168,
        "virtualPath": "System.Threading.Channels.wasm",
        "name": "System.Threading.Channels.dt6f2nm11f.wasm",
        "hash": "sha256-v5EmVwLYB2u2scmqNla2w8Sr6p2BI82XSBPmKzIiq6g=",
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
        "payloadSize": 2530384,
        "virtualPath": "System.Private.CoreLib.wasm",
        "name": "System.Private.CoreLib.nhy35x3ez4.wasm",
        "hash": "sha256-pTWGVOFAvziGpLq3sLmsruJy5n4tQmWJ8R7QUDTyvhk=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 93776,
        "virtualPath": "Platform.Maui.Essentials.Web.wasm",
        "name": "Platform.Maui.Essentials.Web.exf58x5vjc.wasm",
        "hash": "sha256-4hv4eHKIKrYIbpan/xy1zRysKh/LeFIy0BpyXxLXcpo=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 311888,
        "virtualPath": "Platform.Maui.Web.wasm",
        "name": "Platform.Maui.Web.oh6iyvbvup.wasm",
        "hash": "sha256-XJ//1dFb9XxkEGG/2UUyC701YJL6i5Gz4cmbyk+xA1k=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 42064,
        "virtualPath": "Platform.Maui.Web.Maps.wasm",
        "name": "Platform.Maui.Web.Maps.o0701db6mz.wasm",
        "hash": "sha256-eLe+iYZayYShRIjk0aGbEYmA83mjk2xpD5cEE7vZOy8=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 20048,
        "virtualPath": "Platform.Maui.Web.SkiaSharp.wasm",
        "name": "Platform.Maui.Web.SkiaSharp.jxdmptp60b.wasm",
        "hash": "sha256-B00vUmpA/0gjcD4At6rlB7DPUqFkLN3JMTQustIaz+U=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 30800,
        "virtualPath": "Shiny.Maui.Controls.Camera.Web.wasm",
        "name": "Shiny.Maui.Controls.Camera.Web.ch1p0uk72w.wasm",
        "hash": "sha256-wAuku6xmolIL0gchykciVPgml/7TX2n0wpTbsLlLTDA=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 46160,
        "virtualPath": "Shiny.Maui.Controls.MediaElement.Web.wasm",
        "name": "Shiny.Maui.Controls.MediaElement.Web.izdrg03kml.wasm",
        "hash": "sha256-jr8B1zQqQRhjxMS6kCfDm0ILDVgxGmPU0zlBylAAsKw=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 45136,
        "virtualPath": "Shiny.Maui.Controls.Office.Web.wasm",
        "name": "Shiny.Maui.Controls.Office.Web.q1cl5manm2.wasm",
        "hash": "sha256-Ps0lCG2vTyx4VJNj8sRkpOojjbng1X6mvb8pb8qf+lE=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 45648,
        "virtualPath": "Shiny.Maui.Controls.Web.wasm",
        "name": "Shiny.Maui.Controls.Web.r5xkgeav1n.wasm",
        "hash": "sha256-30wb1HV7wlgv6BH+qv2Y4bQFRAr+k4yZs2Jpc/fG7lI=",
        "cache": "force-cache"
      },
      {
        "payloadSize": 2396240,
        "virtualPath": "SampleWeb.wasm",
        "name": "SampleWeb.otxka3lpk4.wasm",
        "hash": "sha256-PK6jaMGSodMVSjfwsG4w6y+guDG/WmxOcXAcMGcyjG4=",
        "cache": "force-cache"
      }
    ],
    "assembly": [],
    "satelliteResources": {
      "ar": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.zo5x0zrnkg.wasm",
          "hash": "sha256-7Yghn6wkAcr0G23Jv/dYxMIkSewo9fKS9cq+ito9VC0=",
          "cache": "force-cache"
        }
      ],
      "ca": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.dj0xhawr86.wasm",
          "hash": "sha256-+Vn4HVpKEwhfTzO7OCfI6qJT1M2iVOx3uE0cIF0BoBs=",
          "cache": "force-cache"
        }
      ],
      "cs": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.14zgz3zwol.wasm",
          "hash": "sha256-wTQQixA1psMjJW8wI6z9n3DnQA4VgP1csuQiMcVT5sw=",
          "cache": "force-cache"
        }
      ],
      "da": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.vsx7uagfek.wasm",
          "hash": "sha256-36zFzSRpOSQjz1T7CyhYIfvoAL4aVwk5jGklwo7Eh/U=",
          "cache": "force-cache"
        }
      ],
      "de": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.tg5yvnqpl7.wasm",
          "hash": "sha256-LWtEj8rPeb1p5enyTFwpS1FDw2hbx8ujXLSzgGSYX9k=",
          "cache": "force-cache"
        }
      ],
      "el": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.7qqo4psyu4.wasm",
          "hash": "sha256-sZp1hdRHxRbk3Yc3pEQ/HvFBN6TdmvTYNxaDGvk/mL4=",
          "cache": "force-cache"
        }
      ],
      "es": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.9ca3lr7kt2.wasm",
          "hash": "sha256-GUjXl58dCHx10XNldPC8NbhdO7Javz8CQKst+SB4wa8=",
          "cache": "force-cache"
        }
      ],
      "fi": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.leqef7ua5x.wasm",
          "hash": "sha256-LcigGxXPMAd0TSLqdkqbrAzd2KlJBtsEEAI/M4Akf54=",
          "cache": "force-cache"
        }
      ],
      "fr": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.n8fic0pc4n.wasm",
          "hash": "sha256-WcZrVny2B/Sr/JPa2DnAD+mVuYRhXICLrVsQHIx79Bo=",
          "cache": "force-cache"
        }
      ],
      "he": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.reom0z62r0.wasm",
          "hash": "sha256-7Y5JGhFJA/f1wR1mY7zF4HvFABMK+ddAh3Wft200HKo=",
          "cache": "force-cache"
        }
      ],
      "hi": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.nsgqd25ecg.wasm",
          "hash": "sha256-eeOLk9eNuw/lUP0AGjF0GiD8J806bB0rSuTDWdF5dVA=",
          "cache": "force-cache"
        }
      ],
      "hr": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.7p4z9uwbv2.wasm",
          "hash": "sha256-dVyrw5tzsLe/Nfw8LGz7+ELaJVnz2AtUZp1eiUOsU5A=",
          "cache": "force-cache"
        }
      ],
      "hu": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.02ayqm2ka3.wasm",
          "hash": "sha256-aPmto05C4/UA44/B4RrQSAX57jhjiNdu6BP3FzawUbI=",
          "cache": "force-cache"
        }
      ],
      "id": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.o286jx0sfx.wasm",
          "hash": "sha256-YIVsfIuoba9/MNiu3T9kzNnKHBKhiHPqi6cH36TX4Co=",
          "cache": "force-cache"
        }
      ],
      "it": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.z124meqqzq.wasm",
          "hash": "sha256-Z9Fw5f0FLAMQPwXVXvswSw4ZzdWSmMw3Ql2yT5HUe6c=",
          "cache": "force-cache"
        }
      ],
      "ja": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.ulr5cwkz7t.wasm",
          "hash": "sha256-/tiIhazKtWOulS1754sUtAk70iBufbQizDw9ugg2T14=",
          "cache": "force-cache"
        }
      ],
      "ko": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.p3ag2nm34i.wasm",
          "hash": "sha256-JbUlEh+C1ZBxj9MENQhemOzVvXs0v0LVZw1nPKrR0II=",
          "cache": "force-cache"
        }
      ],
      "ms": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.mw0isu9v9h.wasm",
          "hash": "sha256-Fvk3tzUWkP1VfCIN/e6Zfl/5RIvs1GH/FFaWHQ1mNgw=",
          "cache": "force-cache"
        }
      ],
      "nb": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.yaodp2e5jx.wasm",
          "hash": "sha256-St1wU9p+zr0IlqGZcwNqxnyoEocd4LDkp7EyzFzUflI=",
          "cache": "force-cache"
        }
      ],
      "nl": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.9jv399hzyk.wasm",
          "hash": "sha256-mwBCkvxCr32QStdY36oU3S9h4vC6KRwckm+xH51ACl8=",
          "cache": "force-cache"
        }
      ],
      "pl": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.2li8f0gj8q.wasm",
          "hash": "sha256-6sCJLTQDAB26HQq05To8XqWeE9orcUIieMxDLGWXGu4=",
          "cache": "force-cache"
        }
      ],
      "pt-BR": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.zmtcq6tpal.wasm",
          "hash": "sha256-C2MKGQCzCwsKO/M4qc7E+JAiYDcqq5Uh5YYQRFlCEJw=",
          "cache": "force-cache"
        }
      ],
      "pt": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.shnuz38p9t.wasm",
          "hash": "sha256-kH5PF/CncNCSVtmQIft7Js/E9oFeSkvxBkAifKg0NGs=",
          "cache": "force-cache"
        }
      ],
      "ro": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.byreip96uy.wasm",
          "hash": "sha256-/RQrCblan2jSCZH/AGb2GGHfB1l2eCGsfyVMr0sKQlY=",
          "cache": "force-cache"
        }
      ],
      "ru": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.fe1vl8pc1s.wasm",
          "hash": "sha256-KQK25ZdLMEiqeu3E516OkBekkw/QvPLDLQJVJjFglEY=",
          "cache": "force-cache"
        }
      ],
      "sk": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.rkhg0jlbid.wasm",
          "hash": "sha256-+/jEvlaNaQ5B8iy0e+LEJRggYvoqlpoQyfY4jIH3Mdg=",
          "cache": "force-cache"
        }
      ],
      "sv": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.5y406zm6iu.wasm",
          "hash": "sha256-89QWZEySL56ls92ecBoyUycoM+xaabsXTVXKZuGZOOo=",
          "cache": "force-cache"
        }
      ],
      "th": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.avybwe1bai.wasm",
          "hash": "sha256-Rm1PU/tY5y9OhcDMz2RmH7DNScS8E0mF1s19ObrZUnQ=",
          "cache": "force-cache"
        }
      ],
      "tr": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.rw5gic1yyw.wasm",
          "hash": "sha256-6xPusMb4fRUGhqw5CncIEzbbPHxugaT5fpHQO3Y2K3E=",
          "cache": "force-cache"
        }
      ],
      "uk": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.8q9gmiiq0n.wasm",
          "hash": "sha256-wGwTmTPJuHfrv4UzJdfDiaH2Gbfw9WnlCTY+eSXIu4s=",
          "cache": "force-cache"
        }
      ],
      "vi": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.w1tgay3eyr.wasm",
          "hash": "sha256-7EZnEp6UfFqZl4hS5u7DNJH50eBVvFxSrU3cMmNaijg=",
          "cache": "force-cache"
        }
      ],
      "zh-HK": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.7b7w8breld.wasm",
          "hash": "sha256-/c6PDFISvS6Yw6xEHOTt7Y37tBMplwaSskrNfpT3YBw=",
          "cache": "force-cache"
        }
      ],
      "zh-Hans": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.0m1dmyb372.wasm",
          "hash": "sha256-aFc2qxl8ESVEX4uv3kr+c7zd9KilG2JGYa4i+SmA944=",
          "cache": "force-cache"
        }
      ],
      "zh-Hant": [
        {
          "payloadSize": 4688,
          "virtualPath": "Microsoft.Maui.Controls.resources.wasm",
          "name": "Microsoft.Maui.Controls.resources.e7sb1zpeuu.wasm",
          "hash": "sha256-dn8zRXWeCtGIBc0UaOBhVTVqnq5dkoatocltC+B/BF0=",
          "cache": "force-cache"
        }
      ]
    },
    "libraryInitializers": [
      {
        "name": "_content/Platform.Maui.Web/Platform.Maui.Web.n0w8or9yvq.lib.module.js"
      }
    ],
    "modulesAfterConfigLoaded": [
      {
        "name": "../_content/Platform.Maui.Web/Platform.Maui.Web.n0w8or9yvq.lib.module.js"
      }
    ]
  },
  "debugLevel": 0,
  "globalizationMode": "sharded",
  "runtimeConfig": {
    "runtimeOptions": {
      "configProperties": {
        "Microsoft.Maui.RuntimeFeature.EnableMauiAspire": false,
        "MVVMTOOLKIT_ENABLE_INOTIFYPROPERTYCHANGING_SUPPORT": true,
        "Microsoft.Extensions.DependencyInjection.VerifyOpenGenericServiceTrimmability": true,
        "System.ComponentModel.DefaultValueAttribute.IsSupported": false,
        "System.ComponentModel.Design.IDesignerHost.IsSupported": false,
        "System.ComponentModel.TypeConverter.EnableUnsafeBinaryFormatterInDesigntimeLicenseContextSerialization": false,
        "System.ComponentModel.TypeDescriptor.IsComObjectDescriptorSupported": false,
        "System.Data.DataSet.XmlSerializationIsSupported": false,
        "System.Diagnostics.Debugger.IsSupported": false,
        "System.Diagnostics.Metrics.Meter.IsSupported": false,
        "System.Diagnostics.Tracing.EventSource.IsSupported": false,
        "System.Globalization.Invariant": false,
        "System.TimeZoneInfo.Invariant": false,
        "System.Linq.Enumerable.IsSizeOptimized": true,
        "System.Net.Http.EnableActivityPropagation": false,
        "System.Net.Http.WasmEnableStreamingResponse": true,
        "System.Net.SocketsHttpHandler.Http3Support": false,
        "System.Reflection.Metadata.MetadataUpdater.IsSupported": false,
        "System.Resources.ResourceManager.AllowCustomResourceTypes": false,
        "System.Resources.UseSystemResourceKeys": false,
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
        "Microsoft.Maui.RuntimeFeature.IsIVisualAssemblyScanningEnabled": false,
        "Microsoft.Maui.RuntimeFeature.IsShellSearchResultsRendererDisplayMemberNameSupported": false,
        "Microsoft.Maui.RuntimeFeature.IsQueryPropertyAttributeSupported": false,
        "Microsoft.Maui.RuntimeFeature.IsImplicitCastOperatorsUsageViaReflectionSupported": false,
        "Microsoft.Maui.RuntimeFeature.AreBindingInterceptorsSupported": true,
        "Microsoft.Maui.RuntimeFeature.IsXamlCBindingWithSourceCompilationEnabled": true,
        "Microsoft.Maui.RuntimeFeature.EnableDiagnostics": false,
        "Microsoft.Maui.RuntimeFeature.IsIncrementalHotReloadEnabled": false,
        "System.Diagnostics.StackTrace.IsLineNumberSupported": false,
        "System.Runtime.CompilerServices.RuntimeFeature.IsMultithreadingSupported": false,
        "Platform.Maui.Web.SplashScreen.Image": "maui-splash.svg",
        "Platform.Maui.Web.SplashScreen.Color": "#5B3FE0",
        "Platform.Maui.Web.SplashScreen.BaseSize": "128,128"
      }
    }
  }
}/*json-end*/);export{po as default,mo as dotnet,go as exit};
