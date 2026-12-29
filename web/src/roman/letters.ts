// Writes Hindi letters (Devanagari) in English letters, the way people type in chat: "यह पेज सेव करता है" becomes "ye page save karta hai".

/** Words that people write in their own way, English words written in Hindi letters, and stiff words that have an easier one. */
const known: Record<string, string> = Object.fromEntries(
  `है hai|हैं hain|हूँ hoon|हो ho|था tha|थी thi|थे the|थीं thin|में mein|नहीं nahi|न na|यह ye|यही yahi|ये ye|वह wo|वही wahi|वे wo|इस is|उस us|इसे ise|उसे use|इसके iske|इसकी iski|इसका iska|उसका uska|उसकी uski|उसके uske|उनके unke|और aur|या ya|तो to|भी bhi|ही hi|का ka|के ke|की ki|को ko|से se|पर par|ने ne|कि ki|जो jo|एक ek|दो do|क्या kya|कौन kaun|कोई koi|कुछ kuch|जब jab|तब tab|अब ab|अभी abhi|कभी kabhi|साथ saath|बाद baad|पहले pehle|पहला pehla|पहली pehli|जहाँ jahan|जहां jahan|वहाँ wahan|यहाँ yahan|लिए liye|रूप roop|गया gaya|गई gayi|गए gaye|किया kiya|दिया diya|लिया liya|नया naya|नई nayi|नए naye|कर kar|हर har|अलग alag|क्योंकि kyunki|इसलिए isliye|लेकिन lekin|फिर phir|सब sab|सभी sabhi|बहुत bahut|दूसरे doosre|दूसरी doosri|दूसरा doosra|दोनों dono|अपने apne|अपना apna|अपनी apni|आपको aapko|आप aap|वाले wale|वाला wala|वाली wali|बार baar|पास paas
|यदि agar|केवल sirf|प्रत्येक har|प्रति har|द्वारा ke dwara|व्यक्ति insaan|आवश्यकता zaroorat|आवश्यक zaroori|उपयोग istemal|यदि agar|तथा aur|एवं aur|किंतु lekin|अतिरिक्त extra|वर्तमान abhi ka|संपादन edit|संपादित edit|अनुरोध request|अनुरोधों requests|उपयोगकर्ता user|उपयोगकर्ताओं users|पृष्ठ page|पृष्ठों pages|चित्र picture|चित्रों pictures|तस्वीर picture|तस्वीरों pictures|छवि picture|छवियों pictures|सेवा service|सेवाओं services|सत्र session|सत्रों sessions|पंक्ति row|पंक्तियों rows|पंक्तियाँ rows|पंक्तियां rows|तालिका table|तालिकाओं tables|स्तंभ column|दस्तावेज़ document|दस्तावेज document|दस्तावेज़ों documents|प्रमाणीकरण login check|सत्यापित check|सत्यापन check|मान्य check|वैध valid|अमान्य galat|त्रुटि error|त्रुटियों errors|विफल fail|विफलता failure|असफल fail|सफल success|सफलता success|स्थिति status|संग्रहीत save|संग्रहित save|सहेजा save|सहेजता save karta|सहेजें save karein|हटा hata|प्रश्न query|क्वेरी query|सूची list|सूचीबद्ध list|शून्य khaali|रद्द cancel|निरस्त cancel|विश्लेषण analysis|नौकरी job|नौकरियों jobs|नौकरियां jobs|कार्य kaam|प्रगति progress|समाप्त khatam|समाप्ति expiry|प्रारंभ shuru|आरंभ shuru|परिवर्तन change|परिवर्तित change|भूमिका role|अनुमति permission|व्यवस्थापक admin|परियोजना project|परियोजनाओं projects|बिक्री sales|आदेश order|आदेशों orders|उद्धरण quotation|उद्धरणों quotations|समीक्षा review|लंबित pending|स्वीकृत approve|अस्वीकृत reject|अस्वीकार reject|अस्वीकृति rejection|प्रतिक्रिया response|उत्पन्न create|संख्या number|गणना ginti|राशि total|सारांश summary|सारांशित summary|समूह group|समूहों groups|समूहीकृत group|प्रवृत्ति trend|संशोधन revision|कार्रवाई action|अभिनेता actor|संकेत signal|अज्ञात unknown|अनाम anonymous|सार्वजनिक public|सक्रिय active|निष्क्रिय inactive|नवीनतम sabse naya|माध्यम zariye|तुरंत turant|सीधे seedha|मौजूद maujood|उपलब्ध available|स्वचालित automatic|पृष्ठभूमि background|जानकारी jaankari|विंडो window|खिड़की window|कुंजी key|मूल्य value|मान value|संदेश message|भेजता bhejta|लौटाता wapas deta|लौटाती wapas deti|पुनः dobara|स्वयं khud|समय time|वर्ष saal|माह mahina|मतदान polling|अपवाद exception|निर्धारित tay|निर्धारण tay|प्राप्त haasil|जाँचता check karta|जांचता check karta|जाँच check|जांच check|चित्रित draw|आरेखण drawing|ड्राइंग drawing|चित्रकारी drawing|कॉन्फ़िगरेशन settings|सेटिंग setting|सेटिंग्स settings|फ़ोल्डर folder|फ़ाइल file|फ़ाइलों files|फाइल file|फाइलों files
|अपलोड upload|डाउनलोड download|पीडीएफ PDF|डीडब्ल्यूजी DWG|एपीआई API|एआई AI|यूआरएल URL|आईडी id|जेपीईजी JPEG|एचटीटीपी HTTP|यूटीसी UTC|बीओएम BOM|पेज page|पेजों pages|पेजर pager|स्टोर store|कोटेशन quotation|ऑर्डर order|लॉक lock|लॉग log|इन in|आउट out|लॉगिन login|लॉगआउट logout|साइन sign|क्लिक click|बटन button|सर्वर server|क्लाइंट client|यूज़र user|यूजर user|डेटा data|डेटाबेस database|टोकन token|कुकी cookie|कैश cache|चेक check|स्कैन scan|पैनल panel|पैनलों panels|लाइन line|लाइनों lines|टेक्स्ट text|मॉडल model|प्रोजेक्ट project|रिकॉर्ड record|सिस्टम system|वर्कर worker|बैकग्राउंड background|रिफ्रेश refresh|रीफ्रेश refresh|ताज़ा refresh|एक्सेस access|ऑडिट audit|क्रेडेंशियल्स credentials|रोटेट rotate|रोटेशन rotation|पाइपलाइन pipeline|ईमेल email|फ्रंटएंड frontend|बैकएंड backend|कॉल call|स्कीमा schema|कॉलम column|टैब tab|राउंड round|ट्रिप trip|ब्राउज़र browser|साइट site|साइटों sites|लोड load|सेट set|सेव save|सेक second|सेकंड second|मिलीसेकंड millisecond|मिनट minute|स्वैप swap|ऑटो auto|स्टेट state|कार्ड card|कार्डों cards|ब्लॉक block|ब्रेकडाउन breakdown|स्नैपशॉट snapshot|टाइप type|होस्ट host|ग्रेस grace|टाइमस्टैम्प timestamp|कैलेंडर calendar|रोलिंग rolling|चार्ट chart|फ़ीड feed|हेडलाइन headline|बैज badge|ट्रेंड trend|पॉइंट्स points|फ़िल्टर filter|फिल्टर filter|ड्राफ्ट draft|ट्रेल trail|रीसेट reset|मर्ज merge|क्लेम claim|कवर cover|सिंक sync|सिंक्रनाइज़ sync|विज़ार्ड wizard|रन run|स्क्रीन screen|लाइव live|लिस्टिंग listing|लिस्ट list|मैप map|ग्रिड grid|मॉड्यूल module|टेम्पलेट template|टेम्प्लेट template|कैटलॉग catalogue|एंडपॉइंट endpoint|डैशबोर्ड dashboard|टाइल tile|एडमिन admin|पॉलिसी policy|कंट्रोलर controller|नियंत्रक controller|हेडर header|रूट route|हैंडलर handler|ज़िप ZIP|ब्लॉब blob|स्टेप step|चरण step|चरणों steps|सोर्स source|स्रोत source|पासवर्ड password|पैकेज package|मेमोरी memory|थ्रेड thread|कतार line|पंजीकरण registration|पंजीकृत register|फॉर्म form|फ़ॉर्म form|कोड code|फ़ंक्शन function|फंक्शन function|इंटरफ़ेस interface|ऑब्जेक्ट object|इंडेक्स index|लिंक link|स्टार्ट start|स्टॉप stop|रीड read|राइट write|एडमिन admin|डिज़ाइनर designer|डिजाइनर designer|क्लास class|डिफ़ॉल्ट default|प्रॉम्प्ट prompt|आउटपुट output|इनपुट input|बैच batch|स्कोप scope|दायरे scope|दायरा scope
|मुफ्त free|मुफ़्त free|मुक्त free|प्रयास koshish|प्रयासों koshishon|पर्याप्त kaafi|प्रतिस्थापन replacement|धारक holder|तालाबंदी lock|प्रस्तुत pesh|संसाधित process|वास्तव asal|स्पष्ट saaf|पारित pass|परित pass|बिल्कुल bilkul|बजाय bajay|स्थान jagah|आदान lena|प्रदान dena|शरीर body|शामिल shaamil|महीना mahina|महीने mahine|करें karo|शुरू shuru|इसमें isme|जिसमें jisme|उनमें unme|उन्हें unhe|जिसे jise|जिसका jiska|कक्षा class|अपवाद exception|दर्ज darj|वापस wapas|वापसी wapas|सख्त sakht|विरुद्ध ke khilaf|खिलाफ khilaf|ख़िलाफ़ khilaf|इस्तेमाल istemal|पता pata|पते pate
|ऐप app|एप्लिकेशन app|टेबल table|डैश dash|डिटेक्टर detector|डिटेक्शन detection|वर्गीकरण classification|वर्गीकृत classify|प्रतीक्षा intezaar|वास्तविक asli|परिणाम result|परिणामों results|घटक component|घटकों components|फ़ील्ड field|डॉट dot|परीक्षण test|परीक्षणों tests|दावा claim|एक्स X|कतारबद्ध line mein|बिंदु point|मास्टर master|लागू apply|कॉलर caller|बाइट्स bytes|कंटेनर container|लक्ष्य target|आकार size|अंतिम aakhri|सीमा limit|जानबूझकर jaanbujhkar|ईएफ EF|माइग्रेशन migration|माइग्रेट migrate|योग्य layak|निष्कर्षण extraction|निर्णय faisla|पोर्ट port|उदाहरण example|ठोस pakka|प्रविष्टि entry|प्रविष्टियां entries|अवधि time|संदर्भ reference|एकल single|बसबार busbar|अंतराल gap|विभाजित alag|लेखन write|प्रोजेक्ट्स projects|स्वामित्व ownership|उपसर्ग prefix|विवरण details|स्ट्रिंग string|इकाई unit|पुष्टि confirm|स्टोरेज storage|स्थानीय local|कार्यकर्ता worker|कार्यकर्ताओं workers|कर्मचारियों workers|पुनरारंभ restart|मानों values|मूल्यों values|मार्ग route|ड्रॉपडाउन dropdown|सूचियाँ lists|सूचियों lists|अधिक zyada|संरक्षित safe|सुरक्षित safe|हैश hash|बॉक्स box|साइड side|कॉपी copy|लेबल label|सामग्री content|ट्रेसिंग tracing|अपडेट update|नो no|ऑप op|रेंडर render|पूल pool|परत layer|रूपांतरण conversion|स्मृति memory|सीपीयू CPU|अन्य doosre|अन्यथा nahi to|निर्भरता dependency|व्यवहार behaviour|डुप्लिकेट duplicate|दिनांक date|स्थानांतरित move|पैरामीटर parameter|अनुबंध contract|पथ path|निकाय body|ऑपरेशन operation|आयत rectangle|फ्रेम frame|शीर्षक title|वर्तनी spelling|ईवेंट event|रिकॉर्डर recorder|पहचान pehchaan|मशीन machine|स्थिरांक constant|अद्वितीय unique|पैटर्न pattern|समीक्षक reviewer|स्टेटमेंट statement|मानचित्र map|मिलान match|ताला lock|ताले lock|तालों locks|बचत save|ओवरराइड override|परिनियोजन deployment|एडिट edit|लैंडिंग landing|एकत्रित ek saath|सबफ़ोल्डर subfolder|पुनरावर्ती recursive|अनुभाग section|पठनीय readable|पार्स parse|मैपिंग mapping|नियम rule|नियमों rules|कन्वेंशन convention|बोर्ड board|प्राधिकरण permission|नीति policy|लैपटॉप laptop|क्रैश crash|फ्लश flush|फ़्लश flush|अनुग्रह grace|स्थापित set|पुनः dobara|प्रक्रिया process|पर्यावरण environment|चर variable|पूर्ववर्ती pehle ke|प्रदाता provider|तृतीय third|पक्ष party|विशेषाधिकार khaas permission|विक्रय sales|रिलीज़ release|जीवनचक्र lifecycle|साझा share|मिनटों minute|सफाई safai|टाइमर timer|डाउन down|पूर्वावलोकन preview|अपरिवर्तित waisa ka waisa|इंफो info|उत्सर्जन output|यहां yahan|नीचे neeche|ऊपर upar|पीछे peeche|जाता jaata|जाती jaati|जाते jaate|आता aata|आती aati|आते aate|खाली khaali|ठीक theek|पूरा poora|पूरी poori|पूरे poore|बारे baare|होना hona`
    .split('|')
    .map((pair) => {
      const word = pair.trim()
      const space = word.indexOf(' ')
      return [word.slice(0, space).normalize('NFC'), word.slice(space + 1)]
    }),
)

const consonants: Record<string, string> = {
  क: 'k', ख: 'kh', ग: 'g', घ: 'gh', ङ: 'n', च: 'ch', छ: 'chh', ज: 'j', झ: 'jh', ञ: 'n', ट: 't', ठ: 'th', ड: 'd', ढ: 'dh', ण: 'n', त: 't', थ: 'th', द: 'd', ध: 'dh', न: 'n',
  प: 'p', फ: 'ph', ब: 'b', भ: 'bh', म: 'm', य: 'y', र: 'r', ल: 'l', व: 'v', श: 'sh', ष: 'sh', स: 's', ह: 'h', ळ: 'l',
}
/** The dot below changes the sound. */
const dotted: Record<string, string> = { क: 'q', ख: 'kh', ग: 'g', ज: 'z', ड: 'd', ढ: 'dh', फ: 'f' }
const vowels: Record<string, string> = { अ: 'a', आ: 'aa', इ: 'i', ई: 'ee', उ: 'u', ऊ: 'oo', ऋ: 'ri', ए: 'e', ऐ: 'ai', ओ: 'o', औ: 'au', ऑ: 'o', ऍ: 'e' }
const signs: Record<string, string> = { 'ा': 'aa', 'ि': 'i', 'ी': 'ee', 'ु': 'u', 'ू': 'oo', 'ृ': 'ri', 'े': 'e', 'ै': 'ai', 'ो': 'o', 'ौ': 'au', 'ॉ': 'o', 'ॅ': 'e' }

interface Sound {
  letter: string
  /** Empty if the letter has no vowel of its own. */
  vowel: string
  /** The short "a" that is not written in Hindi, and often not spoken either. */
  silent: boolean
  nose: boolean
}

function writeWord(word: string): string {
  const sounds: Sound[] = []
  const letters = [...word.normalize('NFD')]
  for (let i = 0; i < letters.length; i++) {
    const letter = letters[i]
    const last = sounds[sounds.length - 1]
    if (consonants[letter]) {
      const dot = letters[i + 1] === '\u093c'
      if (dot) i++
      sounds.push({ letter: (dot && dotted[letter]) || consonants[letter], vowel: 'a', silent: true, nose: false })
    } else if (vowels[letter]) sounds.push({ letter: '', vowel: vowels[letter], silent: false, nose: false })
    else if (!last) continue
    else if (signs[letter]) Object.assign(last, { vowel: signs[letter], silent: false })
    else if (letter === '\u094d') Object.assign(last, { vowel: '', silent: false })
    else if (letter === '\u0902' || letter === '\u0901') last.nose = true
  }

  // "karata" is spoken "karta": the short "a" goes at the end, and between two spoken vowels.
  for (let i = sounds.length - 1; i > 0; i--) {
    const { silent, nose } = sounds[i]
    if (!silent || nose) continue
    const next = sounds[i + 1]
    // "sakht" and "vyast" also end without it, but "mitra" does not.
    if (!next ? sounds[i - 1].vowel !== '' || /^[td]$/.test(sounds[i].letter) : next.vowel !== '' && next.letter !== '' && sounds[i - 1].vowel !== '') sounds[i].vowel = ''
  }

  const spoken = sounds.filter((s) => s.vowel !== '').length
  return sounds
    .map((s, i) => {
      const end = i === sounds.length - 1
      let vowel = s.vowel
      if (vowel === 'aa' && (end || spoken > 1)) vowel = 'a'
      if (vowel === 'ee' && (end || spoken > 1)) vowel = 'i'
      if (vowel === 'oo' && end) vowel = 'u'
      const nose = s.nose ? (/^[pb]/.test(sounds[i + 1]?.letter ?? '') ? 'm' : 'n') : ''
      return s.letter + vowel + nose
    })
    .join('')
}

/** Changes only Hindi letters. Everything else in the text stays as it is. */
export function inEnglishLetters(hindi: string): string {
  const text = hindi
    .normalize('NFC')
    .replaceAll('पुन:', 'पुनः')
    .replace(/[\u0900-\u0963\u0970-\u097f]+/g, (word) => known[word] ?? writeWord(word))
    .replace(/\s*\u0964/g, '.')
  return text.replace(/(^|[.!?]\s+)([a-z])/g, (_, before: string, letter: string) => before + letter.toUpperCase())
}
