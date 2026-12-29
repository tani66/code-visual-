// Names and jobs in Roman Hindi: "change the line" becomes "line badalna".

type Form = 'does' | 'to' | 'of' | 'do'

/** What stands before the verb, with {o} for the thing, and then the verb itself. */
const verbs: Record<string, [string, string]> = {
  'get': ['{o}', 'laa'], 'load': ['{o} load', 'kar'], 'read and understand': ['{o} padhkar', 'samajh'], 'read': ['{o}', 'padh'], 'look up': ['{o}', 'dhoondh'], 'find the type of': ['{o} ka type pata', 'kar'],
  'find': ['{o}', 'dhoondh'], 'search for': ['{o}', 'dhoondh'], 'list': ['{o} ki list', 'laa'], 'work out': ['{o} pata', 'kar'], 'create': ['{o}', 'bana'], 'add up': ['{o} ka total', 'kar'], 'add': ['{o}', 'jod'],
  'make sure of': ['{o} pakka', 'kar'], 'make': ['{o}', 'bana'], 'put together': ['{o} taiyaar', 'kar'], 'change': ['{o}', 'badal'], 'set': ['{o} set', 'kar'], 'remove': ['{o}', 'hata'], 'empty': ['{o} khaali', 'kar'],
  'cancel': ['{o} cancel', 'kar'], 'undo': ['{o} pehle jaisa', 'kar'], 'bring back': ['{o} wapas', 'laa'], 'bring up to date': ['{o} update', 'kar'], 'save': ['{o} save', 'kar'], 'write down': ['{o} note', 'kar'], 'write': ['{o}', 'likh'],
  'check if you are allowed to': ['aapki permission check', 'kar'], 'check': ['{o} check', 'kar'], 'send out': ['{o} sabko', 'bhej'], 'send': ['{o}', 'bhej'], 'tell others about': ['{o} ki khabar doosron ko', 'de'],
  'calculate': ['{o} ka hisaab', 'kar'], 'count': ['{o}', 'gin'], 'convert': ['{o} convert', 'kar'], 'format': ['{o} format', 'kar'], 'take out': ['{o}', 'nikaal'], 'take care of': ['{o}', 'sambhaal'], 'take': ['{o}', 'le'],
  'upload': ['{o} upload', 'kar'], 'download': ['{o} download', 'kar'], 'export': ['{o} export', 'kar'], 'import': ['{o} import', 'kar'], 'start': ['{o} shuru', 'kar'], 'stop': ['{o}', 'rok'], 'run': ['{o}', 'chala'],
  'work on': ['{o} par kaam', 'kar'], 'work with': ['{o} par kaam', 'kar'], 'free': ['{o} free', 'kar'], 'approve': ['{o} approve', 'kar'], 'reject': ['{o} reject', 'kar'], 'hand in': ['{o} submit', 'kar'],
  'log in': ['login', 'kar'], 'log out': ['logout', 'kar'], 'sign up': ['sign up', 'kar'], 'remember': ['{o} yaad', 'rakh'], 'apply': ['{o} apply', 'kar'], 'join': ['{o}', 'jod'], 'copy': ['{o} copy', 'kar'], 'pay': ['{o} ka payment', 'kar'],
  'keep aside': ['{o} alag', 'rakh'], 'book': ['{o} book', 'kar'], 'assign': ['{o} assign', 'kar'], 'move': ['{o} move', 'kar'], 'open': ['{o}', 'khol'], 'close': ['{o} band', 'kar'], 'lock': ['{o} lock', 'kar'], 'unlock': ['{o} unlock', 'kar'],
  'finish': ['{o} poora', 'kar'], 'refresh': ['{o} refresh', 'kar'], 'reset': ['{o} reset', 'kar'], 'draw': ['{o} ki picture', 'bana'], 'print': ['{o} print', 'kar'], 'try to': ['{o} ki koshish', 'kar'], 'choose': ['{o}', 'chun'], 'scan': ['{o} scan', 'kar'],
  'study': ['{o} analyse', 'kar'], 'preview': ['{o} ka preview', 'dikha'], 'rename': ['{o} ka naam', 'badal'], 'replace': ['{o} replace', 'kar'], 'sort': ['{o} sort', 'kar'], 'filter': ['{o} filter', 'kar'], 'show': ['{o}', 'dikha'],
  'confirm': ['{o} confirm', 'kar'], 'answer': ['{o} ka jawab', 'de'], 'place': ['{o}', 'laga'], 'charge': ['{o} ka paisa', 'le'], 'pay back': ['{o} ka paisa wapas', 'kar'], 'tell': ['{o} ko', 'bata'], 'do': ['{o}', 'kar'],
}
const byLength = Object.keys(verbs).sort((a, b) => b.length - a.length)

const special: Record<string, string> = { laa: 'lao', le: 'lo', de: 'do', samajh: 'samjho', nikaal: 'nikalo', sambhaal: 'sambhalo' }
const conjugate = (stem: string, form: Form) =>
  form === 'does' ? `${stem}ta hai` : form === 'to' ? `${stem}na` : form === 'of' ? `${stem}ne` : (special[stem] ?? `${stem}o`)

/** "changes the line" becomes "change the line". The Connector makes the first from the second. */
function plainVerb(job: string): string {
  const [first, ...rest] = job.split(' ')
  const verb = /[^aeiou]ies$/.test(first) ? `${first.slice(0, -3)}y` : /(ch|sh|ss|x|o)es$/.test(first) ? first.slice(0, -2) : first.replace(/s$/, '')
  return [verb, ...rest].join(' ')
}

/** A job such as "get the dashboard summary" or "gets the dashboard summary". Null if it is not one. */
export function job(text: string, form: Form): string | null {
  if (text.includes('"I am still here"')) return `"main yahin hoon" ${conjugate('bol', form)}`
  const you = text.match(/^(logs|signs) you (in|out|up)$/)
  if (you) return job(`${you[1].slice(0, -1)} ${you[2]}`, form)
  const waiting = text.match(/^puts? (.+) in the waiting line$/)
  if (waiting) return `${thing(waiting[1])} line mein ${conjugate('laga', form)}`

  for (const words of new Set([text, plainVerb(text)])) {
    const verb = byLength.find((v) => words === v || words.startsWith(`${v} `))
    if (!verb) continue
    const [before, stem] = verbs[verb]
    const what = thing(words.slice(verb.length).trim())
    // Without a thing, "{o} ka payment" is only "payment".
    const start = what === '' ? before.replace(/\{o\}( (ka|ki|ko|par))? ?/, '') : before.replace('{o}', what)
    return `${start} ${conjugate(stem, form)}`.trim()
  }
  return null
}

const fixed: Record<string, string> = {
  'empty': 'khaali', 'yes': 'haan', 'no': 'nahi', 'the time now': 'abhi ka time', 'an empty list': 'khaali list', 'a list': 'ek list', 'a new id': 'nayi id', 'a new item': 'nayi cheez', 'work': 'kaam',
  'a small set of values': 'kuch values', 'a text put together from values': 'values jodkar bana text', 'a value (see the code)': 'ek value (code mein dekho)',
  '200, it worked': '200, kaam ho gaya', '201, something new was created': '201, kuch naya ban gaya', '202, the work was accepted': '202, kaam le liya gaya', '204, it worked and there is nothing to show': '204, kaam ho gaya aur dikhane ko kuch nahi',
  '400, the data sent was not valid': '400, bheja hua data sahi nahi tha', '401, not logged in': '401, login nahi hai', '403, no permission': '403, permission nahi hai', '404, not found': '404, nahi mila',
  '409, it does not fit with the saved data': '409, save kiye data se mel nahi khata', 'something went wrong': 'kuch gadbad hui', 'it worked': 'kaam ho gaya', 'it did not work': 'kaam nahi hua',
  'not logged in': 'login nahi hai', 'no permission': 'permission nahi hai', 'not found': 'nahi mila', 'the data is not right': 'data sahi nahi hai', 'this is not allowed now': 'abhi iski ijaazat nahi hai', 'an error': 'error',
}

/** A thing or a value: "status of row" becomes "row ka status". Names from the code stay as they are. */
export function thing(text: string): string {
  if (text in fixed) return fixed[text]
  const rules: [RegExp, (...parts: string[]) => string][] = [
    [/^a value \(see the code\) (.+)$/, (a) => `kuch ${a} (code mein dekho)`],
    [/^(.+) \(or (.+) if that is empty\)$/, (a, b) => `${thing(a)} (khaali ho to ${thing(b)})`],
    [/^the number of (.+)$/, (a) => `${thing(a)} ki ginti`],
    [/^the answer from (\S+)$/, (a) => `${a} ka jawab`],
    [/^(.+) plus (.+)$/, (a, b) => `${thing(a)} plus ${thing(b)}`],
    [/^(.+) minus (.+)$/, (a, b) => `${thing(a)} minus ${thing(b)}`],
    [/^(.+) times (.+)$/, (a, b) => `${thing(a)} guna ${thing(b)}`],
    [/^(.+) in the database$/, (a) => `database ke ${thing(a)}`],
    [/^a new (.+)$/, (a) => `naya ${a}`],
    [/^one of the (.+)$/, (a) => `${a} mein se ek`],
    [/^([^"]+?) of (.+)$/, (a, b) => `${thing(b)} ka ${thing(a)}`],
    [/^([^"]+?) by (?:its )?([^"]+)$/, (a, b) => `${b} se ${thing(a)}`],
    [/^([^"]+?) for ([^"]+)$/, (a, b) => `${thing(b)} ke liye ${thing(a)}`],
    [/^([^"]+?) from ([^"]+)$/, (a, b) => `${thing(b)} se ${thing(a)}`],
    [/^([^"]+?) with ([^"]+)$/, (a, b) => `${thing(b)} ke saath ${thing(a)}`],
    [/^([^"]+?) in ([^"]+)$/, (a, b) => `${thing(b)} mein ${thing(a)}`],
    [/^([^"]+?) and ([^"]+)$/, (a, b) => `${thing(a)} aur ${thing(b)}`],
    [/^(?:the|a|an) (.+)$/, (a) => a],
  ]
  for (const [pattern, write] of rules) {
    const match = text.match(pattern)
    if (match) return write(...match.slice(1))
  }
  return text
}

/** "email, name and 3 more" becomes "email, name aur baaki 3". */
export const names = (text: string) =>
  text.replace(/ and (\d+) more$/, ' aur baaki $1').replace(/ and (?=[^,]*$)/, ' aur ').replaceAll('(none)', '(ek bhi nahi)')

/** Something that is true or not: "order is empty" becomes "order khaali hai". */
export function condition(text: string): string {
  if (text.startsWith('this is not true: ')) return `ye sach nahi hai: ${condition(text.slice(18))}`
  for (const [word, hindi] of [[' or ', ' ya '], [' and ', ' aur ']]) {
    const parts = text.split(word)
    if (parts.length > 1 && parts.every((p) => /\b(is|says|contains|does not contain)\b/.test(p))) return parts.map(condition).join(hindi)
  }
  const rules: [RegExp, (...parts: string[]) => string][] = [
    [/^the check "(.+)" says (yes|no)$/, (a, b) => `"${a}" wala check ${b === 'yes' ? 'haan' : 'nahi'} bole`],
    [/^there is (something|nothing) in (.+)$/, (a, b) => `${thing(b)} mein kuch ${a === 'nothing' ? 'nahi ' : ''}hai`],
    [/^(.+) does not contain (.+)$/, (a, b) => `${thing(a)} mein ${thing(b)} nahi hai`],
    [/^(.+) contains (.+)$/, (a, b) => `${thing(a)} mein ${thing(b)} hai`],
    [/^(.+) is (.+) or (less|more)$/, (a, b, c) => `${thing(a)} ${thing(b)} ya usse ${c === 'less' ? 'kam' : 'zyada'} hai`],
    [/^(.+) is (less|more) than (.+)$/, (a, b, c) => `${thing(a)} ${thing(c)} se ${b === 'less' ? 'kam' : 'zyada'} hai`],
    [/^(.+) is not the right kind$/, (a) => `${thing(a)} sahi type ka nahi hai`],
    [/^(.+) is the right kind$/, (a) => `${thing(a)} sahi type ka hai`],
    [/^it is not (.+)$/, (a) => `wo ${a} nahi hai`],
    [/^it is (.+)$/, (a) => `wo ${a} hai`],
    [/^(.+) is not empty$/, (a) => `${thing(a)} khaali nahi hai`],
    [/^(.+) is no$/, (a) => `${thing(a)} "nahi" hai`],
    [/^(.+) is yes$/, (a) => `${thing(a)} "haan" hai`],
    [/^(.+) is not (.+)$/, (a, b) => `${thing(a)} ${thing(b)} nahi hai`],
    [/^(.+) is (.+)$/, (a, b) => `${thing(a)} ${b.split(' or ').map(thing).join(' ya ')} hai`],
  ]
  for (const [pattern, write] of rules) {
    const match = text.match(pattern)
    if (match) return write(...match.slice(1))
  }
  return thing(text)
}
