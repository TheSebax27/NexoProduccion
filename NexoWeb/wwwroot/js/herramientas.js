// ─── Convertidor de imágenes (Canvas API) ────────────────────────────────────

window.nexoConvertirImagen = async (base64Data, mimeOrigen, mimeDestino, maxAncho, maxAlto, calidad) => {
    return new Promise((resolve, reject) => {
        const img = new Image();
        img.onload = () => {
            let w = img.width, h = img.height;
            if (maxAncho > 0 || maxAlto > 0) {
                const rw = maxAncho > 0 ? maxAncho / w : Infinity;
                const rh = maxAlto  > 0 ? maxAlto  / h : Infinity;
                const r  = Math.min(rw, rh, 1);
                w = Math.round(w * r);
                h = Math.round(h * r);
            }
            const canvas = document.createElement('canvas');
            canvas.width = w; canvas.height = h;
            const ctx = canvas.getContext('2d');
            if (mimeDestino === 'image/jpeg') {
                ctx.fillStyle = '#fff';
                ctx.fillRect(0, 0, w, h);
            }
            ctx.drawImage(img, 0, 0, w, h);
            const q = (calidad > 0 && calidad <= 100) ? calidad / 100 : 0.92;
            const result = canvas.toDataURL(mimeDestino, q);
            resolve(result.split(',')[1]);
        };
        img.onerror = () => reject('No se pudo cargar la imagen.');
        img.src = `data:${mimeOrigen};base64,${base64Data}`;
    });
};

window.nexoLeerArchivoBase64 = (file) => {
    return new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onload  = e => resolve(e.target.result.split(',')[1]);
        reader.onerror = () => reject('Error leyendo archivo.');
        reader.readAsDataURL(file);
    });
};

// ─── Convertidor CSV ↔ JSON (client-side) ────────────────────────────────────

window.nexoCSVtoJSON = (csvText, delimitador) => {
    const sep = delimitador || ',';
    const lineas = csvText.trim().split(/\r?\n/);
    if (lineas.length < 2) return '[]';
    const headers = lineas[0].split(sep).map(h => h.trim().replace(/^"|"$/g, ''));
    const rows = [];
    for (let i = 1; i < lineas.length; i++) {
        if (!lineas[i].trim()) continue;
        const vals = lineas[i].split(sep).map(v => v.trim().replace(/^"|"$/g, ''));
        const obj = {};
        headers.forEach((h, idx) => obj[h] = vals[idx] ?? '');
        rows.push(obj);
    }
    return JSON.stringify(rows, null, 2);
};

window.nexoJSONtoCSV = (jsonText, delimitador) => {
    const sep = delimitador || ',';
    let data;
    try { data = JSON.parse(jsonText); } catch { return 'JSON inválido'; }
    if (!Array.isArray(data) || data.length === 0) return '';
    const headers = Object.keys(data[0]);
    const esc = v => {
        const s = String(v ?? '');
        return s.includes(sep) || s.includes('"') || s.includes('\n')
            ? `"${s.replace(/"/g, '""')}"` : s;
    };
    const lines = [headers.map(esc).join(sep)];
    for (const row of data) lines.push(headers.map(h => esc(row[h])).join(sep));
    return lines.join('\r\n');
};

window.nexoLeerArchivoTexto = (file) => {
    return new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onload  = e => resolve(e.target.result);
        reader.onerror = () => reject('Error leyendo archivo.');
        reader.readAsText(file, 'UTF-8');
    });
};

// ─── Texto → Audio (SpeechSynthesis) ─────────────────────────────────────────

window.nexoTTS = (() => {
    let _utt = null;

    return {
        disponible: () => 'speechSynthesis' in window,

        getVoces: () => {
            return window.speechSynthesis.getVoices().map(v => ({
                nombre: v.name,
                lang: v.lang,
                local: v.localService
            }));
        },

        hablar: (texto, vozNombre, velocidad, tono, dotnet) => {
            window.speechSynthesis.cancel();
            _utt = new SpeechSynthesisUtterance(texto);
            if (vozNombre) {
                const voz = window.speechSynthesis.getVoices().find(v => v.name === vozNombre);
                if (voz) _utt.voice = voz;
            }
            _utt.rate  = velocidad ?? 1;
            _utt.pitch = tono     ?? 1;
            _utt.onend = () => dotnet.invokeMethodAsync('OnTTSTerminado');
            window.speechSynthesis.speak(_utt);
        },

        detener: () => { window.speechSynthesis.cancel(); },

        esperarVoces: (dotnet) => {
            const tryLoad = () => {
                const voices = window.speechSynthesis.getVoices();
                if (voices.length > 0) {
                    dotnet.invokeMethodAsync('OnVocesListas');
                } else {
                    window.speechSynthesis.onvoiceschanged = () => dotnet.invokeMethodAsync('OnVocesListas');
                }
            };
            tryLoad();
        }
    };
})();

// ─── Audio → Texto (SpeechRecognition, micrófono) ────────────────────────────

// ─── Quitar fondo (@imgly/background-removal, ESM vía CDN) ───────────────────

window.nexoRemoverFondo = async (base64, mimeType, dotnet) => {
    // esm.sh bundlea lodash y todas las dependencias transitivas; jsdelivr no lo hace
    const ESM_URL = 'https://esm.sh/@imgly/background-removal@1.4.5';
    const CDN_ASSETS = 'https://cdn.jsdelivr.net/npm/@imgly/background-removal@1.4.5/dist/';

    const { removeBackground } = await import(ESM_URL);

    const bytes = atob(base64);
    const arr   = new Uint8Array(bytes.length);
    for (let i = 0; i < bytes.length; i++) arr[i] = bytes.charCodeAt(i);
    const blob = new Blob([arr], { type: mimeType });

    const result = await removeBackground(blob, {
        publicPath: CDN_ASSETS,
        progress: (key, current, total) => {
            if (total > 0 && dotnet)
                dotnet.invokeMethodAsync('OnProgreso', key, Math.round(current / total * 100));
        }
    });

    return new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onload  = e => resolve(e.target.result.split(',')[1]);
        reader.onerror = reject;
        reader.readAsDataURL(result);
    });
};

// ─── Convertidor de audio (AudioContext + lamejs para MP3) ───────────────────

window.nexoConvertirAudio = async (base64, mimeEntrada, formatoSalida, dotnet) => {
    const bytes = atob(base64);
    const arr   = new Uint8Array(bytes.length);
    for (let i = 0; i < bytes.length; i++) arr[i] = bytes.charCodeAt(i);

    dotnet?.invokeMethodAsync('OnProgreso', 'decode', 10);

    const ctx    = new (window.AudioContext || window.webkitAudioContext)();
    const buffer = await ctx.decodeAudioData(arr.buffer.slice(0));
    await ctx.close();

    dotnet?.invokeMethodAsync('OnProgreso', 'decode', 100);

    if (formatoSalida === 'wav')  return nexoAudioBufferToWav(buffer);
    if (formatoSalida === 'mp3')  return nexoAudioBufferToMp3(buffer, dotnet);

    throw new Error('Formato de salida no soportado: ' + formatoSalida);
};

window.nexoAudioBufferToWav = (buffer) => {
    const numCh = buffer.numberOfChannels;
    const sr    = buffer.sampleRate;
    const len   = buffer.length * numCh * 2;
    const ab    = new ArrayBuffer(44 + len);
    const dv    = new DataView(ab);

    const ws = (off, s) => { for (let i = 0; i < s.length; i++) dv.setUint8(off + i, s.charCodeAt(i)); };
    ws(0, 'RIFF'); dv.setUint32(4, 36 + len, true);
    ws(8, 'WAVE'); ws(12, 'fmt '); dv.setUint32(16, 16, true);
    dv.setUint16(20, 1, true); dv.setUint16(22, numCh, true);
    dv.setUint32(24, sr, true); dv.setUint32(28, sr * numCh * 2, true);
    dv.setUint16(32, numCh * 2, true); dv.setUint16(34, 16, true);
    ws(36, 'data'); dv.setUint32(40, len, true);

    let off = 44;
    for (let i = 0; i < buffer.length; i++) {
        for (let ch = 0; ch < numCh; ch++) {
            const s = Math.max(-1, Math.min(1, buffer.getChannelData(ch)[i]));
            dv.setInt16(off, s < 0 ? s * 32768 : s * 32767, true);
            off += 2;
        }
    }

    return new Promise((resolve) => {
        const reader = new FileReader();
        reader.onload = e => resolve(e.target.result.split(',')[1]);
        reader.readAsDataURL(new Blob([ab], { type: 'audio/wav' }));
    });
};

window.nexoAudioBufferToMp3 = async (buffer, dotnet) => {
    if (!window.lamejs) {
        if (!window._lamejsLoading) {
            window._lamejsLoading = new Promise((resolve, reject) => {
                const s   = document.createElement('script');
                s.src     = '/lib/herramientas/lame.min.js';
                s.onload  = resolve;
                s.onerror = () => { window._lamejsLoading = null; reject(new Error('No se pudo cargar la librería de MP3.')); };
                document.head.appendChild(s);
            });
        }
        await window._lamejsLoading;
    }

    const numCh = buffer.numberOfChannels;
    const sr    = buffer.sampleRate;
    const enc   = new lamejs.Mp3Encoder(numCh > 1 ? 2 : 1, sr, 128);
    const data  = [];

    const left  = buffer.getChannelData(0);
    const right = numCh > 1 ? buffer.getChannelData(1) : left;

    const toInt16 = (f32) => {
        const out = new Int16Array(f32.length);
        for (let i = 0; i < f32.length; i++)
            out[i] = Math.max(-32768, Math.min(32767, f32[i] * 32767));
        return out;
    };

    const block = 1152;
    const total = Math.ceil(left.length / block);

    for (let i = 0; i < left.length; i += block) {
        const lc  = toInt16(left.subarray(i, i + block));
        const rc  = toInt16(right.subarray(i, i + block));
        const buf = numCh > 1 ? enc.encodeBuffer(lc, rc) : enc.encodeBuffer(lc);
        if (buf.length > 0) data.push(buf);

        const pct = Math.round(((i / block + 1) / total) * 100);
        if (i % (block * 100) === 0 && dotnet)
            dotnet.invokeMethodAsync('OnProgreso', 'encode', pct);
    }

    const fin = enc.flush();
    if (fin.length > 0) data.push(fin);

    const blob = new Blob(data, { type: 'audio/mpeg' });
    return new Promise((resolve) => {
        const reader = new FileReader();
        reader.onload = e => resolve(e.target.result.split(',')[1]);
        reader.readAsDataURL(blob);
    });
};

// ─── Conversiones extra para archivos ────────────────────────────────────────

window.nexoXMLtoJSON = (xmlText) => {
    const doc  = new DOMParser().parseFromString(xmlText, 'application/xml');
    const err  = doc.querySelector('parsererror');
    if (err) throw new Error('XML inválido: ' + err.textContent.slice(0, 120));
    const xmlToObj = (node) => {
        if (node.nodeType === 3) return node.textContent.trim();
        const obj = {};
        const attrs = Array.from(node.attributes || []);
        attrs.forEach(a => obj['@' + a.name] = a.value);
        const children = Array.from(node.childNodes).filter(n =>
            n.nodeType === 1 || (n.nodeType === 3 && n.textContent.trim()));
        if (children.length === 0) return node.textContent.trim() || null;
        children.forEach(child => {
            const key = child.nodeName === '#text' ? '#text' : child.nodeName;
            const val = xmlToObj(child);
            if (obj[key] === undefined)      obj[key] = val;
            else if (Array.isArray(obj[key])) obj[key].push(val);
            else                              obj[key] = [obj[key], val];
        });
        return obj;
    };
    return JSON.stringify({ [doc.documentElement.nodeName]: xmlToObj(doc.documentElement) }, null, 2);
};

window.nexoJSONtoXML = (jsonText, rootName) => {
    let data;
    try { data = JSON.parse(jsonText); } catch { throw new Error('JSON inválido'); }
    const root = rootName || 'root';
    const toXml = (key, val, indent) => {
        const pad = ' '.repeat(indent);
        if (val === null || val === undefined) return `${pad}<${key}/>`;
        if (typeof val !== 'object') return `${pad}<${key}>${String(val).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;')}</${key}>`;
        if (Array.isArray(val)) return val.map(v => toXml(key, v, indent)).join('\n');
        const escAttr = s => String(s).replace(/&/g,'&amp;').replace(/"/g,'&quot;');
        const attrs  = Object.keys(val).filter(k => k.startsWith('@')).map(k => ` ${k.slice(1)}="${escAttr(val[k])}"`).join('');
        const childs = Object.keys(val).filter(k => !k.startsWith('@') && k !== '#text');
        if (val['#text']) return `${pad}<${key}${attrs}>${val['#text']}</${key}>`;
        if (childs.length === 0) return `${pad}<${key}${attrs}/>`;
        const inner = childs.map(k => toXml(k, val[k], indent + 2)).join('\n');
        return `${pad}<${key}${attrs}>\n${inner}\n${pad}</${key}>`;
    };
    return `<?xml version="1.0" encoding="UTF-8"?>\n${toXml(root, data, 0)}`;
};

window.nexoBase64Encode = (text) => {
    const bytes = new TextEncoder().encode(text);
    let bin = '';
    const chunk = 8192;
    for (let i = 0; i < bytes.length; i += chunk)
        bin += String.fromCharCode(...bytes.subarray(i, i + chunk));
    return btoa(bin);
};
window.nexoBase64Decode = (b64) => {
    try { return new TextDecoder().decode(Uint8Array.from(atob(b64), c => c.charCodeAt(0))); }
    catch { throw new Error('Base64 inválido'); }
};
window.nexoUrlEncode = (text) => encodeURIComponent(text);
window.nexoUrlDecode = (text) => { try { return decodeURIComponent(text); } catch { throw new Error('URL encoding inválido'); } };

window.nexoMarkdownToHTML = async (md) => {
    if (!window.marked) {
        await new Promise((resolve, reject) => {
            const s   = document.createElement('script');
            s.src     = '/lib/herramientas/marked.min.js';
            s.onload  = resolve;
            s.onerror = () => reject(new Error('No se pudo cargar el parser Markdown.'));
            document.head.appendChild(s);
        });
    }
    return window.marked.parse(md);
};

// ─── Audio → Texto (SpeechRecognition, micrófono) ────────────────────────────

window.nexoSTT = (() => {
    let _rec = null;

    return {
        disponible: () => !!(window.SpeechRecognition || window.webkitSpeechRecognition),

        iniciar: (idioma, dotnet) => {
            const SR = window.SpeechRecognition || window.webkitSpeechRecognition;
            if (!SR) return false;
            _rec = new SR();
            _rec.continuous    = true;
            _rec.interimResults = true;
            _rec.lang = idioma || 'es-CO';

            _rec.onresult = e => {
                let final = '', interim = '';
                for (let i = e.resultIndex; i < e.results.length; i++) {
                    if (e.results[i].isFinal) final   += e.results[i][0].transcript;
                    else                      interim += e.results[i][0].transcript;
                }
                dotnet.invokeMethodAsync('OnResultadoSTT', final, interim);
            };
            _rec.onerror = e => dotnet.invokeMethodAsync('OnErrorSTT', e.error);
            _rec.onend   = ()  => dotnet.invokeMethodAsync('OnFinSTT');
            _rec.start();
            return true;
        },

        detener: () => { if (_rec) { _rec.stop(); _rec = null; } }
    };
})();

// ─── OCR (Tesseract.js v5) ────────────────────────────────────────────────────

window.nexoOCR = async (base64, mimeType, idioma, dotnet) => {
    if (!window.Tesseract) {
        await new Promise((resolve, reject) => {
            const s = document.createElement('script');
            s.src = '/lib/herramientas/tesseract.min.js';
            s.onload = resolve;
            s.onerror = () => reject(new Error('No se pudo cargar Tesseract.js.'));
            document.head.appendChild(s);
        });
    }
    const bytes = atob(base64);
    const arr   = new Uint8Array(bytes.length);
    for (let i = 0; i < bytes.length; i++) arr[i] = bytes.charCodeAt(i);
    const url = URL.createObjectURL(new Blob([arr], { type: mimeType }));
    try {
        const worker = await Tesseract.createWorker(idioma || 'spa', 1, {
            logger: m => {
                if (m.status === 'recognizing text' && dotnet)
                    dotnet.invokeMethodAsync('OnProgreso', Math.round(m.progress * 100));
            }
        });
        const { data } = await worker.recognize(url);
        await worker.terminate();
        return { texto: data.text, confianza: Math.round(data.confidence) };
    } finally {
        URL.revokeObjectURL(url);
    }
};

// ─── PDF Tools (pdf-lib.js ESM vía CDN) ──────────────────────────────────────

const _nexoPDFBase64 = (arr) => {
    let s = '';
    const c = 8192;
    for (let i = 0; i < arr.length; i += c)
        s += String.fromCharCode(...arr.subarray(i, i + c));
    return btoa(s);
};

const _nexoPDFLoad = async () => {
    if (!window._pdfLib)
        window._pdfLib = await import('/lib/herramientas/pdf-lib.mjs');
    return window._pdfLib;
};

window.nexoPDFInfo = async (base64) => {
    const { PDFDocument } = await _nexoPDFLoad();
    const doc = await PDFDocument.load(Uint8Array.from(atob(base64), c => c.charCodeAt(0)));
    return { paginas: doc.getPageCount(), titulo: doc.getTitle() ?? null };
};

window.nexoPDFUnir = async (archivos) => {
    const { PDFDocument } = await _nexoPDFLoad();
    const merged = await PDFDocument.create();
    for (const b64 of archivos) {
        const doc   = await PDFDocument.load(Uint8Array.from(atob(b64), c => c.charCodeAt(0)));
        const pages = await merged.copyPages(doc, doc.getPageIndices());
        pages.forEach(p => merged.addPage(p));
    }
    return _nexoPDFBase64(await merged.save());
};

window.nexoPDFDividir = async (base64, rangoStr) => {
    const { PDFDocument } = await _nexoPDFLoad();
    const doc    = await PDFDocument.load(Uint8Array.from(atob(base64), c => c.charCodeAt(0)));
    const total  = doc.getPageCount();
    const indices = new Set();
    for (const p of rangoStr.split(',')) {
        const t = p.trim();
        if (t.includes('-')) {
            const partes = t.split('-');
            const a = parseInt(partes[0]) - 1;
            const b = parseInt(partes[1]) - 1;
            if (isNaN(a) || isNaN(b)) throw new Error(`Rango inválido: "${t}"`);
            if (a > b) throw new Error(`Rango invertido: "${t}" (el primer número debe ser menor)`);
            for (let i = Math.max(0, a); i <= Math.min(b, total - 1); i++) indices.add(i);
        } else {
            const n = parseInt(t) - 1;
            if (isNaN(n)) throw new Error(`Número de página inválido: "${t}"`);
            if (n >= 0 && n < total) indices.add(n);
        }
    }
    if (indices.size === 0) throw new Error(`El rango "${rangoStr}" no contiene páginas válidas (el PDF tiene ${total} páginas).`);
    const nuevo  = await PDFDocument.create();
    const copied = await nuevo.copyPages(doc, [...indices].sort((a, b) => a - b));
    copied.forEach(p => nuevo.addPage(p));
    return _nexoPDFBase64(await nuevo.save());
};

window.nexoPDFRotar = async (base64, grados) => {
    const { PDFDocument, degrees } = await _nexoPDFLoad();
    const doc = await PDFDocument.load(Uint8Array.from(atob(base64), c => c.charCodeAt(0)));
    doc.getPages().forEach(p => p.setRotation(degrees(grados)));
    return _nexoPDFBase64(await doc.save());
};

// ─── Lector de código de barras desde imagen (ZXing.js) ──────────────────────

window.nexoLeerCodigoBarras = async (base64, mimeType) => {
    if (!window.ZXing) {
        await new Promise((resolve, reject) => {
            const s = document.createElement('script');
            s.src = '/lib/herramientas/zxing.min.js';
            s.onload = resolve;
            s.onerror = () => reject(new Error('No se pudo cargar ZXing.'));
            document.head.appendChild(s);
        });
    }
    const bytes = atob(base64);
    const arr   = new Uint8Array(bytes.length);
    for (let i = 0; i < bytes.length; i++) arr[i] = bytes.charCodeAt(i);
    const url = URL.createObjectURL(new Blob([arr], { type: mimeType }));
    try {
        const reader = new ZXing.BrowserMultiFormatReader();
        const result = await reader.decodeFromImageUrl(url);
        return { texto: result.getText(), formato: String(result.getBarcodeFormat()) };
    } finally {
        URL.revokeObjectURL(url);
    }
};

// ─── Hash de archivo (crypto.subtle nativo, sin librerías) ───────────────────

window.nexoHashArchivo = async (base64) => {
    const bytes  = Uint8Array.from(atob(base64), c => c.charCodeAt(0));
    const toHex  = (buf) => Array.from(new Uint8Array(buf)).map(b => b.toString(16).padStart(2, '0')).join('');
    const [sha256buf, sha1buf] = await Promise.all([
        crypto.subtle.digest('SHA-256', bytes.buffer),
        crypto.subtle.digest('SHA-1',   bytes.buffer)
    ]);
    return { sha256: toHex(sha256buf), sha1: toHex(sha1buf), bytes: bytes.length };
};

// ─── Formateador / validador JSON ─────────────────────────────────────────────

window.nexoFormatearJSON = (json) => {
    let data;
    try { data = JSON.parse(json); } catch (e) {
        const m = e.message.match(/position (\d+)/);
        throw new Error(`JSON inválido${m ? ` en posición ${m[1]}` : ''}: ${e.message}`);
    }
    return JSON.stringify(data, null, 2);
};
window.nexoMinificarJSON = (json) => {
    try { return JSON.stringify(JSON.parse(json)); }
    catch (e) { throw new Error('JSON inválido: ' + e.message); }
};

// ─── Diff de texto (diff-match-patch) ────────────────────────────────────────

window.nexoDiffTexto = async (a, b) => {
    if (!window.diff_match_patch) {
        await new Promise((resolve, reject) => {
            const s = document.createElement('script');
            s.src = '/lib/herramientas/diff_match_patch.js';
            s.onload = resolve;
            s.onerror = () => reject(new Error('No se pudo cargar diff-match-patch.'));
            document.head.appendChild(s);
        });
    }
    const dmp   = new diff_match_patch();
    const diffs = dmp.diff_main(a, b);
    dmp.diff_cleanupSemantic(diffs);
    return { html: dmp.diff_prettyHtml(diffs), inserciones: diffs.filter(d => d[0] === 1).length, eliminaciones: diffs.filter(d => d[0] === -1).length };
};

// ─── Generador de contraseñas seguras (crypto.getRandomValues) ───────────────

window.nexoGenerarContrasenas = (longitud, mayus, minus, nums, simbs, cantidad) => {
    const sets = [];
    if (mayus)  sets.push('ABCDEFGHIJKLMNOPQRSTUVWXYZ');
    if (minus)  sets.push('abcdefghijklmnopqrstuvwxyz');
    if (nums)   sets.push('0123456789');
    if (simbs)  sets.push('!@#$%*()-_=+[]{}|;:,.<>?');
    if (sets.length === 0) return [];
    const chars = sets.join('');
    const result = [];
    for (let p = 0; p < (cantidad || 1); p++) {
        const arr      = new Uint32Array(longitud + sets.length);
        const shuffle  = new Uint32Array(longitud);
        crypto.getRandomValues(arr);
        crypto.getRandomValues(shuffle);
        const pwd = sets.map((s, i) => s[arr[i] % s.length]);
        for (let i = pwd.length; i < longitud; i++) pwd.push(chars[arr[i] % chars.length]);
        for (let i = pwd.length - 1; i > 0; i--) {
            const j = shuffle[i] % (i + 1);
            [pwd[i], pwd[j]] = [pwd[j], pwd[i]];
        }
        result.push(pwd.join(''));
    }
    return result;
};

// ─── Comprimir imágenes en lote (Canvas API + JSZip) ─────────────────────────

window.nexoComprimirLote = async (archivos, maxAncho, maxAlto, calidad, mimeDestino, dotnet) => {
    if (!window.JSZip) {
        await new Promise((resolve, reject) => {
            const s = document.createElement('script');
            s.src = '/lib/herramientas/jszip.min.js';
            s.onload = resolve;
            s.onerror = () => reject(new Error('No se pudo cargar JSZip.'));
            document.head.appendChild(s);
        });
    }
    const zip = new JSZip();
    const ext = mimeDestino === 'image/png' ? 'png' : mimeDestino === 'image/webp' ? 'webp' : 'jpg';
    const q   = calidad / 100;

    const nombresUsados = new Set();
    const fallidos = [];

    for (let idx = 0; idx < archivos.length; idx++) {
        const { base64, nombre, mimeOriginal } = archivos[idx];
        dotnet?.invokeMethodAsync('OnProgreso', idx + 1, archivos.length);

        try {
            const b64result = await new Promise((resolve, reject) => {
                const img = new Image();
                img.onload = () => {
                    let w = img.width, h = img.height;
                    if (maxAncho > 0 || maxAlto > 0) {
                        const r = Math.min(
                            maxAncho > 0 ? maxAncho / w : Infinity,
                            maxAlto  > 0 ? maxAlto  / h : Infinity,
                            1
                        );
                        w = Math.round(w * r); h = Math.round(h * r);
                    }
                    const cv = document.createElement('canvas');
                    cv.width = w; cv.height = h;
                    const ctx = cv.getContext('2d');
                    if (mimeDestino === 'image/jpeg') { ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, w, h); }
                    ctx.drawImage(img, 0, 0, w, h);
                    resolve(cv.toDataURL(mimeDestino, q).split(',')[1]);
                };
                img.onerror = () => reject(new Error(`Imagen inválida: ${nombre}`));
                img.src = `data:${mimeOriginal};base64,${base64}`;
            });

            let nombreBase = nombre.replace(/\.[^.]+$/, '') + '.' + ext;
            if (nombresUsados.has(nombreBase)) {
                let n = 2;
                const stem = nombre.replace(/\.[^.]+$/, '');
                while (nombresUsados.has(`${stem} (${n}).${ext}`)) n++;
                nombreBase = `${stem} (${n}).${ext}`;
            }
            nombresUsados.add(nombreBase);
            const bytes = Uint8Array.from(atob(b64result), c => c.charCodeAt(0));
            zip.file(nombreBase, bytes);
        } catch (e) {
            fallidos.push(nombre);
        }
    }

    if (nombresUsados.size === 0) throw new Error('Ninguna imagen pudo procesarse.');
    if (fallidos.length > 0) console.warn('Imágenes con error:', fallidos.join(', '));

    const zipBlob = await zip.generateAsync({ type: 'blob' });
    return new Promise(resolve => {
        const reader = new FileReader();
        reader.onload = e => resolve(e.target.result.split(',')[1]);
        reader.readAsDataURL(zipBlob);
    });
};
