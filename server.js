// MK Model Viewer – máy chủ nhỏ: nhận file Inventor, đẩy lên APS, yêu cầu chuyển đổi, cấp token cho Viewer.
import 'dotenv/config';
import express from 'express';
import multer from 'multer';
import fs from 'node:fs/promises';
import path from 'node:path';

const { APS_CLIENT_ID, APS_CLIENT_SECRET, APS_BUCKET, PORT = 8080 } = process.env;
const APS_READY = !!(APS_CLIENT_ID && APS_CLIENT_SECRET && APS_BUCKET);
if (!APS_READY) console.warn('Chưa cấu hình APS trong .env -> chỉ chạy chế độ ngoại tuyến (/offline.html).');
const APS = 'https://developer.api.autodesk.com';
const app = express();
const upload = multer({ dest: 'uploads/', limits: { fileSize: 500 * 1024 * 1024 } });
app.use(express.static('public'));
app.use(express.json());
app.get('/api/status', (_req, res) => res.json({ aps: APS_READY }));
app.use('/api', (req, res, next) => APS_READY ? next() : res.status(503).json({ error: 'Chưa cấu hình APS trong file .env', hint: 'Dùng chế độ ngoại tuyến tại /offline.html' }));

// ---------- Token ----------
const cache = {};
async function token(scope) {
  const c = cache[scope];
  if (c && c.exp > Date.now() + 60_000) return c.tok;
  const r = await fetch(`${APS}/authentication/v2/token`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/x-www-form-urlencoded',
      Authorization: 'Basic ' + Buffer.from(`${APS_CLIENT_ID}:${APS_CLIENT_SECRET}`).toString('base64'),
    },
    body: new URLSearchParams({ grant_type: 'client_credentials', scope }),
  });
  if (!r.ok) throw new Error('Lấy token thất bại: ' + (await r.text()));
  const j = await r.json();
  cache[scope] = { tok: j.access_token, exp: Date.now() + j.expires_in * 1000 };
  return j.access_token;
}
const internal = () => token('data:read data:write data:create bucket:create bucket:read');
const urnOf = id => Buffer.from(id).toString('base64').replace(/=/g, '').replace(/\+/g, '-').replace(/\//g, '_');

async function ensureBucket() {
  const t = await internal();
  const r = await fetch(`${APS}/oss/v2/buckets/${APS_BUCKET}/details`, { headers: { Authorization: `Bearer ${t}` } });
  if (r.ok) return;
  const c = await fetch(`${APS}/oss/v2/buckets`, {
    method: 'POST', headers: { Authorization: `Bearer ${t}`, 'Content-Type': 'application/json' },
    body: JSON.stringify({ bucketKey: APS_BUCKET, policyKey: 'persistent' }),
  });
  if (!c.ok && c.status !== 409) throw new Error('Tạo bucket thất bại: ' + (await c.text()));
}

// Upload qua signed S3 URL (cách APS khuyến nghị hiện nay)
async function putObject(name, buf) {
  const t = await internal();
  const key = encodeURIComponent(name);
  const base = `${APS}/oss/v2/buckets/${APS_BUCKET}/objects/${key}/signeds3upload`;
  const s = await fetch(base, { headers: { Authorization: `Bearer ${t}` } });
  if (!s.ok) throw new Error('Không lấy được URL upload: ' + (await s.text()));
  const { uploadKey, urls } = await s.json();
  const p = await fetch(urls[0], { method: 'PUT', body: buf });
  if (!p.ok) throw new Error('Upload S3 thất bại: ' + p.status);
  const f = await fetch(base, {
    method: 'POST', headers: { Authorization: `Bearer ${t}`, 'Content-Type': 'application/json' },
    body: JSON.stringify({ uploadKey }),
  });
  if (!f.ok) throw new Error('Hoàn tất upload thất bại: ' + (await f.text()));
  return (await f.json()).objectId;
}

async function translate(objectId, rootFilename) {
  const t = await internal();
  const input = { urn: urnOf(objectId) };
  if (rootFilename) Object.assign(input, { compressedUrn: true, rootFilename });
  const r = await fetch(`${APS}/modelderivative/v2/designdata/job`, {
    method: 'POST',
    headers: { Authorization: `Bearer ${t}`, 'Content-Type': 'application/json', 'x-ads-force': 'true' },
    body: JSON.stringify({ input, output: { formats: [{ type: 'svf2', views: ['2d', '3d'] }] } }),
  });
  if (!r.ok) throw new Error('Gửi lệnh chuyển đổi thất bại: ' + (await r.text()));
  return input.urn;
}

// ---------- API ----------
app.get('/api/token', async (_req, res, next) => {
  try {
    await token('viewables:read');
    const c = cache['viewables:read'];
    res.json({ access_token: c.tok, expires_in: Math.floor((c.exp - Date.now()) / 1000) });
  } catch (e) { next(e); }
});

app.get('/api/models', async (_req, res, next) => {
  try {
    await ensureBucket();
    const t = await internal();
    const r = await fetch(`${APS}/oss/v2/buckets/${APS_BUCKET}/objects?limit=100`, { headers: { Authorization: `Bearer ${t}` } });
    const j = await r.json();
    res.json((j.items || []).map(o => ({ name: o.objectKey, urn: urnOf(o.objectId), size: o.size })));
  } catch (e) { next(e); }
});

// .ipt/.idw: gửi thẳng. .iam: phải nén .zip cùng các .ipt (Pack and Go) và gửi kèm rootFilename = tên file .iam
app.post('/api/models', upload.single('model'), async (req, res, next) => {
  try {
    if (!req.file) return res.status(400).json({ error: 'Chưa chọn file' });
    const name = req.file.originalname;
    const ext = path.extname(name).toLowerCase();
    let root = (req.body.root || '').trim() || null;
    if (ext === '.iam') return res.status(400).json({ error: 'File .iam cần nén .zip cùng các file chi tiết (Pack and Go) rồi tải lên file .zip.' });
    if (ext === '.zip' && !root) return res.status(400).json({ error: 'Hãy nhập tên file chính trong .zip, ví dụ CumTruc.iam' });
    await ensureBucket();
    const buf = await fs.readFile(req.file.path);
    const objectId = await putObject(name, buf);
    const urn = await translate(objectId, ext === '.zip' ? root : null);
    await fs.unlink(req.file.path).catch(() => {});
    res.json({ name, urn });
  } catch (e) { next(e); }
});

app.get('/api/models/:urn/status', async (req, res, next) => {
  try {
    const t = await internal();
    const r = await fetch(`${APS}/modelderivative/v2/designdata/${req.params.urn}/manifest`, { headers: { Authorization: `Bearer ${t}` } });
    if (r.status === 404) return res.json({ status: 'n/a' });
    const j = await r.json();
    const msgs = (j.derivatives || []).flatMap(d => d.messages || []).map(m => m.message);
    res.json({ status: j.status, progress: j.progress, messages: msgs });
  } catch (e) { next(e); }
});

app.use((err, _req, res, _next) => {
  console.error(err);
  const hint = /capacity exceeded/i.test(err.message)
    ? 'Hub APS đã hết hạn mức Model Derivative hoặc chưa chọn gói. Kiểm tra Hub analytics / Hub settings, tạo hub riêng gói Free, hoặc dùng chế độ ngoại tuyến (/offline.html).'
    : undefined;
  res.status(500).json({ error: err.message, hint });
});
app.listen(PORT, () => console.log(`MK Model Viewer chạy tại http://localhost:${PORT}`));
