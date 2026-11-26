// Cắt tệp âm thanh phép bổ trợ do người dùng gửi (m4a, nhiều hiệu ứng nối nhau, cách nhau bằng khoảng lặng) thành từng đoạn WAV đơn âm.
//   node tools/audio/cut-spell-sounds.mjs <tệp m4a> <thư mục xuất> [--chrome <đường dẫn chrome.exe>] [--rate 32000] [--max-seconds 15]
// Chrome không giao diện giải mã AAC (decodeAudioData) và đổi tần số lấy mẫu bằng OfflineAudioContext, nên không cần ffmpeg.
// Đoạn = chuỗi âm vượt -50 dB, tách bằng khoảng lặng từ 0,25 giây trở lên; đoạn dài hơn --max-seconds (nhạc nền cuối video) bị bỏ.
// Mỗi đoạn: thêm 30 ms trước và 120 ms sau, vào dần 8 ms và tắt dần 60 ms để không bị tiếng click, chuẩn hóa đỉnh về 0,9.
// Đầu ra: spell_01.wav ... spell_NN.wav, index.json (thời điểm trong tệp gốc) và audition.html (trang nghe thử từng đoạn).
import { chromium } from 'file:///D:/github-code/game%20test/tools/smoke/node_modules/playwright-core/index.mjs';
import fs from 'node:fs';
import path from 'node:path';

function arg(name, fallback) {
    const index = process.argv.indexOf(name);
    if (index >= 0 && index + 1 < process.argv.length) {
        return process.argv[index + 1];
    }
    return fallback;
}

const input = process.argv[2];
const outDir = process.argv[3];
if (!input || !outDir) {
    console.error('Cách dùng: node cut-spell-sounds.mjs <tệp m4a> <thư mục xuất> [--chrome <chrome.exe>] [--rate 32000] [--max-seconds 15]');
    process.exit(1);
}
const chromePath = arg('--chrome', 'C:/Program Files/Google/Chrome/Application/chrome.exe');
const outRate = Number(arg('--rate', '32000'));
const maxSeconds = Number(arg('--max-seconds', '15'));
fs.mkdirSync(outDir, { recursive: true });

const browser = await chromium.launch({ headless: true, executablePath: chromePath });
const page = await browser.newPage();
await page.goto('about:blank');

const result = await page.evaluate(async function (args) {
    const binary = atob(args.base64);
    const array = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) {
        array[i] = binary.charCodeAt(i);
    }
    const decoder = new OfflineAudioContext(2, 1, 44100);
    const buffer = await decoder.decodeAudioData(array.buffer);
    const rate = buffer.sampleRate;
    const frames = buffer.length;
    const left = buffer.getChannelData(0);
    const right = buffer.numberOfChannels > 1 ? buffer.getChannelData(1) : left;

    // đường bao: căn bậc hai trung bình bình phương mỗi 20 ms, đổi ra dB
    const windowSize = Math.round(rate * 0.02);
    const count = Math.floor(frames / windowSize);
    const loud = new Array(count);
    for (let w = 0; w < count; w++) {
        let sum = 0;
        for (let i = w * windowSize; i < (w + 1) * windowSize; i++) {
            const v = (left[i] + right[i]) * 0.5;
            sum += v * v;
        }
        const rms = Math.sqrt(sum / windowSize);
        const db = rms > 0 ? 20 * Math.log10(rms) : -120;
        loud[w] = db > -50;
    }
    // gộp thành đoạn: đóng đoạn khi im lặng liên tục >= 0,25 giây
    const minQuiet = Math.round(0.25 / 0.02);
    const spans = [];
    let begin = -1;
    let last = -1;
    let quiet = 0;
    for (let w = 0; w < count; w++) {
        if (loud[w]) {
            if (begin < 0) {
                begin = w;
            }
            last = w;
            quiet = 0;
        } else if (begin >= 0) {
            quiet++;
            if (quiet >= minQuiet) {
                spans.push([begin, last]);
                begin = -1;
            }
        }
    }
    if (begin >= 0) {
        spans.push([begin, last]);
    }

    const clips = [];
    for (let s = 0; s < spans.length; s++) {
        const startSec = spans[s][0] * 0.02;
        const endSec = (spans[s][1] + 1) * 0.02;
        if (endSec - startSec > args.maxSeconds) {
            continue;
        }
        const nextStart = s + 1 < spans.length ? spans[s + 1][0] * 0.02 : frames / rate;
        const from = Math.max(0, startSec - 0.03);
        const to = Math.min(nextStart - 0.02, endSec + 0.12);
        const firstSample = Math.floor(from * rate);
        const length = Math.floor((to - from) * rate);
        // đơn âm: trung bình hai kênh
        const mono = new Float32Array(length);
        for (let i = 0; i < length; i++) {
            mono[i] = (left[firstSample + i] + right[firstSample + i]) * 0.5;
        }
        const source = new AudioBuffer({ length: length, numberOfChannels: 1, sampleRate: rate });
        source.copyToChannel(mono, 0);
        const outLength = Math.floor(length * args.outRate / rate);
        const render = new OfflineAudioContext(1, outLength, args.outRate);
        const node = render.createBufferSource();
        node.buffer = source;
        node.connect(render.destination);
        node.start();
        const rendered = await render.startRendering();
        const data = rendered.getChannelData(0);
        // vào dần 8 ms, tắt dần 60 ms
        const fadeIn = Math.round(args.outRate * 0.008);
        const fadeOut = Math.round(args.outRate * 0.06);
        for (let i = 0; i < fadeIn && i < data.length; i++) {
            data[i] *= i / fadeIn;
        }
        for (let i = 0; i < fadeOut && i < data.length; i++) {
            data[data.length - 1 - i] *= i / fadeOut;
        }
        let peak = 0;
        for (let i = 0; i < data.length; i++) {
            const a = Math.abs(data[i]);
            if (a > peak) {
                peak = a;
            }
        }
        const gain = peak > 0 ? 0.9 / peak : 1;
        const pcm = new Int16Array(data.length);
        for (let i = 0; i < data.length; i++) {
            pcm[i] = Math.round(Math.max(-1, Math.min(1, data[i] * gain)) * 32767);
        }
        let text = '';
        const bytes = new Uint8Array(pcm.buffer);
        for (let i = 0; i < bytes.length; i += 0x8000) {
            text += String.fromCharCode.apply(null, bytes.subarray(i, Math.min(i + 0x8000, bytes.length)));
        }
        clips.push({
            index: clips.length + 1,
            start: startSec,
            end: endSec,
            seconds: data.length / args.outRate,
            peakBefore: peak,
            pcm: btoa(text)
        });
    }
    return { rate: rate, seconds: frames / rate, clips: clips };
}, { base64: fs.readFileSync(input).toString('base64'), outRate: outRate, maxSeconds: maxSeconds });

function wavHeader(sampleCount, rate) {
    const header = Buffer.alloc(44);
    header.write('RIFF', 0);
    header.writeUInt32LE(36 + sampleCount * 2, 4);
    header.write('WAVE', 8);
    header.write('fmt ', 12);
    header.writeUInt32LE(16, 16);
    header.writeUInt16LE(1, 20);
    header.writeUInt16LE(1, 22);
    header.writeUInt32LE(rate, 24);
    header.writeUInt32LE(rate * 2, 28);
    header.writeUInt16LE(2, 32);
    header.writeUInt16LE(16, 34);
    header.write('data', 36);
    header.writeUInt32LE(sampleCount * 2, 40);
    return header;
}

const index = [];
for (const clip of result.clips) {
    const pcm = Buffer.from(clip.pcm, 'base64');
    const name = 'spell_' + String(clip.index).padStart(2, '0');
    fs.writeFileSync(path.join(outDir, name + '.wav'), Buffer.concat([wavHeader(pcm.length / 2, outRate), pcm]));
    index.push({
        name: name,
        sourceStart: Number(clip.start.toFixed(2)),
        sourceEnd: Number(clip.end.toFixed(2)),
        seconds: Number(clip.seconds.toFixed(2)),
        bytes: pcm.length + 44
    });
    console.log(name, 'gốc ' + clip.start.toFixed(2) + '-' + clip.end.toFixed(2) + ' giây, dài ' + clip.seconds.toFixed(2) + ' giây, ' + (pcm.length + 44) + ' byte');
}
fs.writeFileSync(path.join(outDir, 'index.json'), JSON.stringify(index, null, 2));

// trang nghe thử: mỗi đoạn một nút phát, kèm thời điểm trong tệp gốc và ghi chú (hints.json trong thư mục xuất, nếu có: { "spell_07": "ghi chú" })
let hints = {};
const hintsPath = path.join(outDir, 'hints.json');
if (fs.existsSync(hintsPath)) {
    hints = JSON.parse(fs.readFileSync(hintsPath, 'utf8'));
}
const rows = index.map(function (item) {
    const hint = hints[item.name] || '';
    return '<tr><td>' + item.name + '</td><td>' + item.sourceStart + ' - ' + item.sourceEnd + ' s</td><td>' + item.seconds + ' s</td>' +
        '<td><audio controls preload="none" src="' + item.name + '.wav"></audio></td><td>' + hint + '</td></tr>';
}).join('\n');
fs.writeFileSync(path.join(outDir, 'audition.html'),
    '<!doctype html><html lang="vi"><head><meta charset="utf-8"><title>Nghe thử âm thanh phép bổ trợ</title>' +
    '<style>body{font:15px Segoe UI,sans-serif;background:#10161c;color:#e8e2d0;margin:24px}table{border-collapse:collapse}' +
    'td,th{padding:6px 14px;border-bottom:1px solid #2c3944;text-align:left}audio{height:32px}</style></head><body>' +
    '<h2>Nghe thử ' + index.length + ' đoạn cắt từ tệp phép bổ trợ</h2>' +
    '<p>Mỗi hàng là một đoạn hiệu ứng; cho tôi biết số đoạn nào là Tốc Biến, Thiêu Đốt, v.v. để gắn đúng vào game.</p>' +
    '<table><tr><th>Đoạn</th><th>Trong tệp gốc</th><th>Dài</th><th>Phát</th><th>Nhận định (đoán theo hình dạng sóng)</th></tr>\n' + rows + '\n</table></body></html>');
console.log('đã ghi', index.length, 'đoạn vào', outDir);
await browser.close();
