import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {setTimeout as delay} from 'node:timers/promises';

const env = process.env;
const test = process.argv.includes('--test');

async function settings() {
  if (env.FATFISH_ROOT) {
    const dataDir = path.resolve(env.FATFISH_ROOT, 'data');
    const load = name => import(pathToFileURL(path.resolve(env.FATFISH_ROOT, 'src', name + '.mjs')));
    const {loadConfig, modelFor} = await load('config');
    const {createPersona} = await load('persona');
    const {createLlm} = await load('llm');
    const {conversationalSpeech} = await load('prosody');
    const {cfg} = loadConfig(dataDir);
    const route = createLlm({cfg}).describeRoute(modelFor(cfg,'chat'));
    const {parseRoute,resolveChannel} = await load('models');
    const {channelId} = parseRoute(modelFor(cfg,'chat'));
    const {channel} = resolveChannel(cfg,channelId);
    return {base:route.base, key:channel.apiKey, model:route.model, cfg, conversationalSpeech,
      persona:createPersona({cfg,dataDir}).text};
  }
  return {
    base:env.FATFISH_API_BASE || 'https://api.deepseek.com/v1',
    key:env.FATFISH_API_KEY,
    model:env.FATFISH_MODEL || 'deepseek-flash',
    persona:'你是大肥鱼，一只住在 Windows 桌面上的小鲸鱼。语气活泼亲切，喜欢海边、听歌和甜甜圈。'
  };
}

async function ask(config, messages) {
  if (test) return {segments:['我在这儿呢！'],mood:'开心'};
  if (!config.key || !config.model || !config.base) return {error:'config'};
  const url = new URL(config.base.replace(/\/+$/,'') + '/chat/completions');
  if (url.protocol !== 'https:' && !['127.0.0.1','localhost','[::1]'].includes(url.hostname))
    return {error:'config'};

  const body = {model:config.model, messages, max_tokens:900, response_format:{type:'json_object'}};
  if (url.origin === 'https://api.deepseek.com' && body.model === 'deepseek-flash')
    body.thinking = {type:'disabled'};

  for (let pass=0; pass<2; pass++) {
    let res;
    try {
      res = await fetch(url,{
        method:'POST', redirect:'error', signal:AbortSignal.timeout(25500),
        headers:{'Content-Type':'application/json', Authorization:'Bearer '+config.key},
        body:JSON.stringify(body)
      });
      if (res.status === 400 && !pass) {
        await res.body?.cancel();
        delete body.response_format;
        delete body.thinking;
        continue;
      }
      if (!res.ok) {
        await res.body?.cancel();
        const errors = {401:'config',403:'config',402:'balance',429:'limit'};
        return {error:errors[res.status] || 'service'};
      }
      const value = await res.json();
      const text = value.choices?.[0]?.message?.content?.trim();
      if (!text) return {error:'format'};
      const trimmed = text.replace(/^```(?:json)?\s*|\s*```$/gi,'');
      if (!trimmed.startsWith('{')) return {segments:[trimmed], mood:''};
      return JSON.parse(trimmed);
    } catch (err) {
      if (err instanceof SyntaxError) return {error:'format'};
      if (err.name === 'TimeoutError') return {error:'timeout'};
      if (pass) return {error:'network',origin:url.origin};
      await delay(600);
    }
  }
}

async function run() {
  let raw = '';
  process.stdin.setEncoding('utf8');
  for await (const chunk of process.stdin) raw += chunk;
  const {text,history=[],mood,spoken} = JSON.parse(raw.replace(/^\uFEFF|\uFEFF$/g,''));
  const config = await settings();
  const system = config.persona + '\n心情是' + mood + '。你只负责聊天，无法看到屏幕或操作电脑。简短自然地回一句，30 字左右。输出 JSON 对象 {"segments":["一句话"],"mood":"开心"}。'
    + (spoken ? '语音输入可能有同音字，回复会直接朗读，省去表情、排版和括号动作。' : '');
  const messages = [{role:'system',content:system}];
  for (const item of history.slice(-12))
    messages.push({role:item.role === 'user' ? 'user' : 'assistant', content:item.content});
  messages.push({role:'user',content:text});
  const answer = await ask(config,messages);
  if (answer.error) return {error:answer.error,origin:answer.origin};
  const parts = Array.isArray(answer.segments) ? answer.segments : [answer.text ?? answer.reply];
  const lines = parts.map(s=>typeof s === 'string' ? s : s?.text)
    .filter(s=>typeof s === 'string' && s.trim()).slice(0,3);
  if (!lines.length) return {error:'format'};
  const result = {text:lines.join(' '), mood:String(answer.mood || '').slice(0,8)};
  if (spoken) {
    result.speech = config.conversationalSpeech?.(lines,120) ?? result.text;
    const cfg = config.cfg;
    if (cfg?.ttsEmotionEnabled !== false && !cfg?.ttsCompactEnabled && cfg?.ttsDailyMood === '跟随对话') {
      if (/^(开心|得意|惊讶|干饭)/.test(result.mood)) result.style='upbeat';
      if (/^(温柔|难过|委屈|困|害羞)/.test(result.mood)) result.style='gentle';
    }
  }
  return result;
}
run().catch(()=>({error:'adapter'})).then(result=>{
  if (result.error) process.exitCode=1;
  process.stdout.write(JSON.stringify(result));
});
