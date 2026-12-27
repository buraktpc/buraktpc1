// QuickJS'te bulunmayan genel nesneler + saglayicilarin kullandigi moduller.
// Ana uygulama su islevleri saglar: __fetch(json) -> Promise<json>, __sleep(ms) -> Promise, __log(text)
import 'core-js/actual/url';
import 'core-js/actual/url-search-params';
import { Buffer } from 'buffer';
import cheerio from 'cheerio-without-node-native';
import CryptoJS from 'crypto-js';

const g = globalThis;
g.global = g;
g.window = g.window || g;
g.self = g.self || g;
g.Buffer = Buffer;
g.process = g.process || { env: {}, nextTick: (f, ...a) => Promise.resolve().then(() => f(...a)) };
g.atob = (s) => Buffer.from(String(s), 'base64').toString('latin1');
g.btoa = (s) => Buffer.from(String(s), 'latin1').toString('base64');
g.TextEncoder = g.TextEncoder || class { encode(s = '') { return new Uint8Array(Buffer.from(s, 'utf8')); } };
g.TextDecoder = g.TextDecoder || class { decode(b) { return b ? Buffer.from(b.buffer || b, b.byteOffset || 0, b.byteLength).toString('utf8') : ''; } };

const text = (a) => a.map((x) => {
  if (x instanceof Error) return x.message;
  if (typeof x === 'object') { try { return JSON.stringify(x); } catch (e) { return String(x); } }
  return String(x);
}).join(' ');
g.console = {};
['log', 'info', 'warn', 'error', 'debug'].forEach((k) => { g.console[k] = (...a) => __log(text(a)); });

let timer = 0;
const timers = new Set();
g.setTimeout = (f, ms, ...a) => {
  const id = ++timer;
  timers.add(id);
  __sleep(Number(ms) || 0).then(() => { if (timers.delete(id)) f(...a); });
  return id;
};
g.clearTimeout = (id) => { timers.delete(id); };
g.setInterval = (f, ms, ...a) => {
  const id = ++timer;
  timers.add(id);
  const loop = () => __sleep(Math.max(10, Number(ms) || 0)).then(() => { if (timers.has(id)) { f(...a); return loop(); } });
  loop();
  return id;
};
g.clearInterval = g.clearTimeout;

class Headers {
  constructor(init) {
    this.map = {};
    if (init instanceof Headers) Object.assign(this.map, init.map);
    else if (Array.isArray(init)) init.forEach(([k, v]) => this.set(k, v));
    else if (init) Object.keys(init).forEach((k) => this.set(k, init[k]));
  }
  get(k) { const v = this.map[String(k).toLowerCase()]; return v === undefined ? null : v; }
  set(k, v) { this.map[String(k).toLowerCase()] = String(v); }
  append(k, v) { const old = this.get(k); this.set(k, old === null ? v : old + ', ' + v); }
  has(k) { return this.get(k) !== null; }
  delete(k) { delete this.map[String(k).toLowerCase()]; }
  forEach(f) { Object.keys(this.map).forEach((k) => f(this.map[k], k, this)); }
  entries() { return Object.entries(this.map)[Symbol.iterator](); }
  keys() { return Object.keys(this.map)[Symbol.iterator](); }
  [Symbol.iterator]() { return this.entries(); }
}
g.Headers = Headers;
g.AbortController = g.AbortController || class {
  constructor() { this.signal = { aborted: false, addEventListener() {}, removeEventListener() {} }; }
  abort() { this.signal.aborted = true; }
};

g.fetch = async (input, init = {}) => {
  const url = typeof input === 'string' ? input : input.url || String(input);
  const headers = new Headers(init.headers);
  let body = init.body;
  if (body !== undefined && body !== null && typeof body !== 'string') {
    if (body instanceof URLSearchParams && !headers.has('content-type')) headers.set('content-type', 'application/x-www-form-urlencoded');
    body = String(body);
  }
  const r = JSON.parse(await __fetch(JSON.stringify({
    url, method: (init.method || 'GET').toUpperCase(), headers: headers.map,
    body: body === undefined ? null : body, follow: init.redirect !== 'manual',
  })));
  if (r.error) throw new TypeError('Network request failed: ' + r.error);
  const bytes = () => Buffer.from(r.body, 'base64');
  const response = {
    ok: r.status >= 200 && r.status < 300, status: r.status, statusText: '', url: r.url,
    redirected: r.url !== url, headers: new Headers(r.headers),
    text: async () => bytes().toString('utf8'),
    json: async () => JSON.parse(bytes().toString('utf8')),
    arrayBuffer: async () => new Uint8Array(bytes()).buffer,
  };
  response.clone = () => response;
  return response;
};

// Saglayicilarin kullandigi kadariyla axios.
const request = async (config) => {
  let url = config.url;
  if (config.baseURL && !/^https?:/i.test(url)) url = config.baseURL.replace(/\/$/, '') + '/' + url.replace(/^\//, '');
  if (config.params) {
    const q = new URLSearchParams(config.params).toString();
    if (q) url += (url.includes('?') ? '&' : '?') + q;
  }
  const headers = new Headers(config.headers);
  let body = config.data;
  if (body && typeof body === 'object' && !(body instanceof URLSearchParams)) {
    body = JSON.stringify(body);
    if (!headers.has('content-type')) headers.set('content-type', 'application/json');
  }
  const r = await fetch(url, { method: config.method, headers, body, redirect: config.maxRedirects === 0 ? 'manual' : 'follow' });
  let data;
  if (config.responseType === 'arraybuffer') data = await r.arrayBuffer();
  else {
    data = await r.text();
    if (config.responseType !== 'text') { try { data = JSON.parse(data); } catch (e) { /* duz metin */ } }
  }
  const response = { data, status: r.status, headers: r.headers.map, config, request: { responseURL: r.url } };
  const valid = config.validateStatus || ((s) => s >= 200 && s < 300);
  if (!valid(r.status)) throw Object.assign(new Error('Request failed with status code ' + r.status), { response, config, isAxiosError: true });
  return response;
};
const createAxios = (defaults = {}) => {
  const merge = (c) => ({ ...defaults, ...c, headers: { ...defaults.headers, ...(c && c.headers) } });
  const a = (u, c) => request(merge(typeof u === 'string' ? { ...c, url: u } : u));
  a.request = a;
  ['get', 'delete', 'head'].forEach((m) => { a[m] = (url, c) => a({ ...c, url, method: m }); });
  ['post', 'put', 'patch'].forEach((m) => { a[m] = (url, data, c) => a({ ...c, url, data, method: m }); });
  a.create = (c) => createAxios(merge(c));
  a.defaults = defaults;
  return a;
};
const axios = createAxios();
axios.default = axios;

const modules = {
  'cheerio-without-node-native': cheerio, 'react-native-cheerio': cheerio, cheerio,
  'crypto-js': CryptoJS, axios, buffer: { Buffer },
};
g.require = (name) => {
  if (modules[name]) return modules[name];
  throw new Error('Desteklenmeyen modul: ' + name);
};

g.__runProvider = async (source, settings, args) => {
  g.SCRAPER_SETTINGS = settings;
  const module = { exports: {} };
  new Function('module', 'exports', 'require', source)(module, module.exports, g.require);
  const getStreams = module.exports.getStreams || (module.exports.default && module.exports.default.getStreams) || g.getStreams;
  if (typeof getStreams !== 'function') throw new Error('getStreams bulunamadi');
  const result = await getStreams(...args);
  return JSON.stringify(Array.isArray(result) ? result : []);
};
