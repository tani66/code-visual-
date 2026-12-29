// Every sentence that Code Visual writes itself, in Roman Hindi. Sentences with names in them have a pattern.
import { condition, job, names, thing } from './words.ts'

/** Sentences that are always the same. */
const same: Record<string, string> = {
  // The boxes
  'The page you see': 'Jo page aap dekhte ho', 'Takes the message': 'Message leta hai', 'Does the work': 'Asli kaam karta hai', 'Works after the click': 'Click ke baad kaam karta hai', 'Another program': 'Koi doosra program', 'Keeps the data': 'Data sambhal kar rakhta hai',
  'External service': 'Bahar ki service', 'Your page': 'Aapka page', 'Your screen': 'Aapki screen', 'Backend: works behind the screen': 'Backend: screen ke peeche ka kaam', 'Outside your app': 'Aapki app ke bahar', 'Saved data': 'Save kiya hua data',
  'The browser shows the page you see.': 'Browser wo page dikhata hai jo aap dekhte ho.',
  'A controller is like a front desk. Every message comes here first.': 'Controller reception jaisa hai. Har message pehle yahin aata hai.',
  'A service is like a worker in the back room. It does the real job.': 'Service peeche ke kamre mein kaam karne wale jaisi hai. Asli kaam yahi karti hai.',
  'An external service is another program. Your app asks it for help.': 'Bahar ki service ek doosra program hai. Aapki app usse madad leti hai.',
  'The database is like a big notebook. Everything that is saved is in it.': 'Database ek badi copy jaisa hai. Jo bhi save hota hai, isi mein likha hota hai.',
  'A background worker is like someone in the back office. It does the slow work, so the page does not have to wait.': 'Background worker peeche ke office mein baithe insaan jaisa hai. Lamba kaam wahi karta hai, taaki page ko rukna na pade.',

  // Problems and small things on the website
  'No answer from the Connector. Is it running?': 'Connector jawab nahi de raha. Kya wo chal raha hai?', 'The folder could not be loaded. Reload the page.': 'Folder load nahi hua. Page reload karo.', 'This file could not be opened. It may be too big.': 'Ye file nahi khuli. Shayad bahut badi hai.', 'less than 1 ms': '1 ms se bhi kam',

  // Steps
  'The page sends a message to the backend.': 'Page backend ko ek message bhejta hai.', 'The backend gets the message.': 'Message backend tak pahunch gaya.', 'The backend received the message': 'Backend ko message mil gaya',
  'We are not sure which controller got it.': 'Pakka nahi ki kis controller ko mila.', 'We are not sure which controller got it': 'Pakka nahi ki kis controller ko mila',
  'The page gets the answer: it worked.': 'Page ko jawab mila: kaam ho gaya.', 'The page gets the answer: it did not work.': 'Page ko jawab mila: kaam nahi hua.',
  'The background work is done.': 'Background ka kaam poora ho gaya.', 'The background work is over, but something went wrong on the way.': 'Background ka kaam khatam hua, par beech mein kuch gadbad hui.',
  'The worker has nothing more to do and waits for the next work': 'Worker ke paas ab koi kaam nahi, wo agle kaam ka intezaar karta hai',
  'No page waits for an answer. The page asks later, or shows the result the next time it is opened': 'Koi page jawab ka intezaar nahi karta. Page baad mein poochta hai, ya agli baar khulne par result dikhata hai',
  'It took less than a second.': 'Ek second se bhi kam laga.', 'It took 1 second.': '1 second laga.', 'It went wrong here.': 'Gadbad yahin hui.',
  'The result: yes.': 'Result: haan.', 'The result: no.': 'Result: nahi.', 'The result: empty.': 'Result: khaali.', 'The result: an empty list.': 'Result: khaali list.', 'The result: it worked.': 'Result: kaam ho gaya.', 'The result: it did not work.': 'Result: kaam nahi hua.',
  'The result is hidden, because it is secret.': 'Result chhupa hua hai, kyunki wo secret hai.',
  'The answer came back': 'Jawab wapas aaya', 'The answer 404 came back: not found': 'Jawab 404 aaya: nahi mila', 'The answer had no status number, so we are not sure': 'Jawab mein status number nahi tha, isliye pakka nahi',
  'The app used the database': 'App ne database use kiya',

  // Why
  'The page needed data to show. This kind of message is called GET. It only reads and changes nothing.': 'Page ko dikhane ke liye data chahiye tha. Aise message ko GET kehte hain. Ye sirf padhta hai, kuch badalta nahi.',
  'Someone pressed a button, or the page needed some work done. This kind of message is called POST.': 'Kisi ne button dabaya, ya page ko koi kaam karwana tha. Aise message ko POST kehte hain.',
  'Something was deleted on the page. This kind of message is called DELETE.': 'Page par kuch delete kiya gaya. Aise message ko DELETE kehte hain.', 'The page needed something from the backend.': 'Page ko backend se kuch chahiye tha.',
  'The address of the message, called a URL, belongs to this function.': 'Message ka pata, jise URL kehte hain, isi function ka hai.',
  'A background worker runs all the time behind the app. It waits for work and does it by itself, so the page does not have to wait.': 'Background worker app ke peeche hamesha chalta rehta hai. Wo kaam ka intezaar karta hai aur khud kar deta hai, taaki page ko rukna na pade.',

  // When it fails
  'No controller was found for this URL. The URL may be wrong': 'Is URL ke liye koi controller nahi mila. Shayad URL galat hai', 'The URL is right, but it does not accept this method (GET, POST)': 'URL sahi hai, par ye tareeka (GET, POST) nahi chalta',
  'You need to log in first': 'Pehle login karna padega', 'You do not have permission for this': 'Aapko iski permission nahi hai',
  'it worked': 'kaam ho gaya', 'it worked and something new was created': 'kaam ho gaya aur kuch naya bana', 'it worked and there is nothing to show': 'kaam ho gaya aur dikhane ko kuch nahi', 'there was a problem': 'kuch dikkat hui',
  'the browser was sent to another place': 'browser ko doosri jagah bheja gaya', 'the browser sent data that is not valid': 'browser ne jo data bheja wo sahi nahi tha', 'not logged in': 'login nahi hai', 'no permission': 'permission nahi hai',
  'what was asked for was not found': 'jo maanga tha wo nahi mila', "something was wrong with the browser's request": 'browser ke message mein kuch gadbad thi', 'something went wrong inside the server': 'server ke andar kuch gadbad hui',

  // What happened this time
  'It worked.': 'Kaam ho gaya.', 'It did not work.': 'Kaam nahi hua.', 'It read from the database once.': 'Database se ek baar padha.', 'Nothing was saved or changed.': 'Kuch save ya change nahi hua.', 'Fine this time.': 'Is baar sab theek.', 'Not this time. Nothing was saved.': 'Is baar nahi. Kuch save nahi hua.',
  'The page needs this data to show it to you.': 'Page ko ye data aapko dikhane ke liye chahiye.',

  // What the backend does
  'One by one:': 'Ek ek karke:', 'Only in a special case:': 'Sirf khaas haalat mein:', 'Otherwise:': 'Warna:', 'Saves this in the database.': 'Ise database mein save karta hai.',
  'Checks if you are logged in. If not, it stops.': 'Check karta hai ki aap login ho. Nahi to ruk jaata hai.', 'Checks if you have permission. If not, it stops.': 'Check karta hai ki aapko permission hai. Nahi to ruk jaata hai.',
  'Checks if what was asked for exists. If not, it stops: not found.': 'Check karta hai ki jo maanga hai wo hai ya nahi. Nahi to ruk jaata hai: nahi mila.',

  // The code
  'Repeat this several times:': 'Ise kai baar karo:', 'Try this:': 'Ye karke dekho:', 'At the end, always do this:': 'Aakhir mein ye hamesha karo:', 'Open something, use it, and close it at the end:': 'Kuch kholo, use karo, aur aakhir mein band karo:', 'Let only one at a time do this:': 'Ek baar mein sirf ek hi ye kare:',
  'In all other cases:': 'Baaki sab mein:', 'When it fits this:': 'Jab ye match ho:', 'Otherwise, do this:': 'Warna ye karo:',
  'Does one more small thing. You can see it in the code.': 'Ek aur chhota kaam karta hai. Code mein dekh sakte ho.', 'Prepares an empty place to keep a value.': 'Value rakhne ke liye khaali jagah banata hai.',
  'Stops here, because the job is done.': 'Yahin rukta hai, kyunki kaam ho gaya.', 'Passes the same error on.': 'Wahi error aage bhej deta hai.', 'Stops repeating.': 'Dohrana band karta hai.', 'Skips to the next one.': 'Isko chhodkar agle par jaata hai.',
  'Runs a small piece of code.': 'Code ka ek chhota hissa chalata hai.', 'Saves all the changes in the database.': 'Saare badlaav database mein save karta hai.', 'Starts a group of changes.': 'Kai badlaav ek saath shuru karta hai.', 'Starts a group of changes. Either all of them are saved, or none.': 'Kai badlaav ek saath shuru karta hai. Ya to sab save honge, ya ek bhi nahi.',
  'Either all of them are saved, or none.': 'Ya to sab save honge, ya ek bhi nahi.', 'Makes the whole group of changes final.': 'Saare badlaav pakke kar deta hai.', 'Undoes the whole group of changes.': 'Saare badlaav wapas le leta hai.', 'If it is empty, it stops with an error.': 'Khaali ho to error dekar ruk jaata hai.',
  'Stops if the browser no longer waits for the answer.': 'Agar browser ab jawab ka intezaar nahi kar raha, to ruk jaata hai.', 'Writes a line in the log.': 'Log mein ek line likhta hai.', 'Sends the answer back.': 'Jawab wapas bhejta hai.', 'You can see them in the code.': 'Code mein dekh sakte ho.', 'You can see it in the code.': 'Code mein dekh sakte ho.',

  // Files
  'First choose your project folder on the Connect screen.': 'Pehle Connect screen par apna project folder chuno.', 'This step was not found.': 'Ye step nahi mila.', 'Not sure what called this.': 'Pakka nahi ki ise kisne chalaya.', 'The URL of this request is not known.': 'Is message ka URL pata nahi.',
  'This URL was not found in the frontend code, so we are not sure which file the button is in.': 'Ye URL frontend ke code mein nahi mila, isliye pakka nahi ki button kis file mein hai.',
  'This backend was not found in the chosen folder.': 'Chune hue folder mein ye backend nahi mila.', 'This backend is already running with Code Visual.': 'Ye backend pehle se Code Visual ke saath chal raha hai.',
  'Enter the full folder path, for example C:\\Users\\name\\project': 'Folder ka poora path daalo, jaise C:\\Users\\name\\project', 'This folder was not found. Check the path.': 'Ye folder nahi mila. Path check karo.', "This folder is too big. Choose only your project's folder.": 'Ye folder bahut bada hai. Sirf apne project ka folder chuno.', 'The window could not be opened.': 'Window nahi khul payi.',

  // Tools
  'the database, where the data stays saved': 'database, jahan data save rehta hai', 'another program that the app asks for help': 'doosra program, jisse app madad leti hai', 'a program on this computer that the app starts for this work': 'isi computer ka ek program, jise app is kaam ke liye chalati hai', 'a ready-made library': 'bani-banayi library',
  "keeps files on Microsoft's servers": 'files Microsoft ke server par rakhta hai', "keeps files on Amazon's servers": 'files Amazon ke server par rakhta hai', "keeps files on Google's servers": 'files Google ke server par rakhta hai', 'passes messages between programs': 'ek program se doosre program tak message pahunchata hai',
  'looks at a picture and finds lines, boxes and shapes in it': 'picture dekhkar usme lines, boxes aur shapes dhoondhta hai', 'turns the pages of a PDF into pictures': 'PDF ke pages ko pictures mein badalta hai', 'reads the text of a PDF': 'PDF ka text padhta hai', 'reads and makes PDF files': 'PDF files padhta aur banata hai', 'makes PDF files': 'PDF files banata hai',
  'reads the text in a picture': 'picture mein likha text padhta hai', 'draws, resizes and saves pictures': 'pictures banata, chhota-bada karta aur save karta hai', 'changes pictures from one kind to another': 'picture ko ek type se doosre type mein badalta hai', 'reads CAD drawings (DWG and DXF files)': 'CAD drawings (DWG aur DXF files) padhta hai', 'reads CAD drawings (DXF files)': 'CAD drawings (DXF files) padhta hai',
  'an AI that reads text and pictures and answers questions about them': 'ek AI, jo text aur pictures padhkar unke baare mein jawab deta hai', 'runs trained AI models': 'taiyaar AI models chalata hai', 'reads and makes Excel files': 'Excel files padhta aur banata hai', 'reads and makes Excel and Word files': 'Excel aur Word files padhta aur banata hai', 'reads and makes Word and Excel files': 'Word aur Excel files padhta aur banata hai', 'reads and makes CSV files': 'CSV files padhta aur banata hai',
  'sends and reads email': 'email bhejta aur padhta hai', 'sends email': 'email bhejta hai', 'sends text messages': 'SMS bhejta hai', 'takes payments': 'payment leta hai', 'remembers data for a short time, so it is found faster': 'data thodi der yaad rakhta hai, taaki jaldi mile', 'runs work later, in the background': 'kaam baad mein, background mein karta hai', 'runs work at set times': 'tay time par kaam karta hai',
  'stores passwords in a safe way': 'password surakshit tareeke se rakhta hai', 'makes and checks the pass you get after you log in': 'login ke baad milne wala pass banata aur check karta hai', 'checks who you are': 'check karta hai ki aap kaun ho', 'keeps secrets safe': 'secrets surakshit rakhta hai',

  "talks to Amazon's servers": 'Amazon ke servers se baat karta hai', 'reads and makes Word files': 'Word files padhta aur banata hai', 'works with tables of data: sorts, filters and adds up': 'data ki tables par kaam karta hai: sort, filter aur total', 'does fast calculations with many numbers': 'bahut saare numbers ka hisaab jaldi karta hai',
  'draws charts': 'charts banata hai', 'connects the app with AI models': 'app ko AI models se jodta hai', 'looks at a picture and finds things in it': 'picture dekhkar usme cheezein dhoondhta hai',

  // The folder map
  'The pages that the backend fills with data': 'Wo pages jinme backend data bharta hai', 'Extra commands for the backend': 'Backend ke liye alag se commands', 'The door for the server that runs the app': 'App chalane wale server ke liye darwaza', 'Which address belongs to which function': 'Kaunsa pata kis function ka hai', "The backend's packages": 'Backend ke packages',
  'Tells Python that this folder holds code': 'Python ko batata hai ki is folder mein code hai', 'The settings of the backend': 'Backend ki settings', 'The admin page of the backend': 'Backend ka admin page', 'The settings of this part of the app': 'App ke is hisse ki settings', 'Fixed values that other files use': 'Tay values, jo doosri files use karti hain',
  'Your project': 'Aapka project', 'We are not sure what this is for': 'Pakka nahi ki ye kis kaam ka hai', 'Settings or keys. The values inside are not shown here': 'Settings ya keys. Andar ki values yahan nahi dikhti', 'Reception: messages from the browser arrive here': 'Reception: browser ke messages yahan aate hain', 'Code that does the real work': 'Asli kaam karne wala code',
  'The shape of the data: what each thing contains': 'Data ka dhaancha: kis cheez mein kya hota hai', 'The main things the app works with': 'App jin mukhya cheezon par kaam karti hai', 'The shape of data sent between the browser and the backend': 'Browser aur backend ke beech jaane wale data ka dhaancha', 'Code that talks to the database': 'Database se baat karne wala code', 'Code that loads and saves data in the database': 'Database se data laane aur save karne wala code',
  'Changes made to the database so far': 'Database mein ab tak hue badlaav', 'Promises: what each service can do': 'Vaade: kaunsi service kya kar sakti hai', 'Code that runs before and after every message': 'Har message se pehle aur baad mein chalne wala code', 'Small helper functions': 'Chhote madad karne wale functions', 'Settings for running the app': 'App chalane ki settings', 'Files sent straight to the browser': 'Seedha browser ko bheji jaane wali files', 'The actual code is here': 'Asli code yahan hai',
  'Small parts of the screen: buttons, forms, tables': 'Screen ke chhote hisse: buttons, forms, tables', 'Whole screens': 'Poori screens', 'Reusable pieces of React logic': 'React ka baar baar use hone wala code', 'Code that calls the backend': 'Backend ko message bhejne wala code', 'Images, icons and fonts': 'Images, icons aur fonts', 'Colors, sizes and styling': 'Rang, size aur design',
  'The part of the app you cannot see: takes messages and does the work': 'App ka wo hissa jo dikhta nahi: messages leta hai aur kaam karta hai', 'The part of the app you see on the screen': 'App ka wo hissa jo screen par dikhta hai', 'One folder for each thing the app can do': 'App ke har kaam ka alag folder', 'Code used in many places': 'Kai jagah use hone wala code', 'Screens and the addresses they open at': 'Screens aur wo pate jin par wo khulti hain', 'Decides which screen opens for which address': 'Tay karta hai ki kis pate par kaunsi screen khulegi',
  'The frame around the screens: header, sidebar': 'Screens ke aas-paas ka frame: header, sidebar', 'Data the screens remember while the app is open': 'App khuli rehne tak screens jo data yaad rakhti hain', 'Data and rules behind a screen': 'Ek screen ke peeche ka data aur niyam', 'Who is allowed to do what': 'Kaun kya kar sakta hai', 'Login: finding out who the user is': 'Login: user kaun hai ye pata karna', "Reading the app's settings": 'App ki settings padhna', 'Code that reads data from the database': 'Database se data padhne wala code',
  'Work that runs on its own, without a button': 'Bina button ke, apne aap chalne wala kaam', 'Code that calls services outside the app': 'App ke bahar ki services se baat karne wala code', "The app's diary: what happened and when": 'App ki diary: kab kya hua', 'Documents about the project': 'Project ke documents', 'Settings for running the app on servers': 'Server par app chalane ki settings', 'Steps that build and check the code automatically': 'Code ko apne aap build aur check karne ke steps',
  'Checks that run before a Git commit': 'Git commit se pehle hone wali checking', 'Settings for Claude Code': 'Claude Code ki settings', 'Checks that the code works correctly': 'Code sahi chal raha hai ya nahi, iski checking', 'The backend starts here': 'Backend yahin se shuru hota hai', 'Startup settings of the backend': 'Backend shuru hone ki settings', "The frontend's packages and commands": 'Frontend ke packages aur commands', 'Exact package versions. Not edited by hand': 'Packages ke pakke versions. Haath se nahi badalte',
  'Settings for running and building the frontend': 'Frontend chalane aur build karne ki settings', 'The page that opens in the browser': 'Browser mein khulne wala page', 'React starts here': 'React yahin se shuru hota hai', 'The outermost React screen': 'React ki sabse bahar wali screen', 'Notes about the project': 'Project ke baare mein notes', 'How to pack the app into a container': 'App ko container mein pack karne ka tareeka', 'Which files Git should ignore': 'Git kaunsi files chhod de',
  "The backend project's details and packages": 'Backend project ki details aur packages', 'The list of all .NET projects': 'Saare .NET projects ki list', 'A React screen or part of one': 'React ki screen ya uska hissa', 'Frontend code': 'Frontend ka code', 'Settings, often for servers or automatic builds': 'Settings, aksar server ya automatic build ke liye', 'Commands for the database': 'Database ke commands', 'Text to read': 'Padhne ka text', 'Image': 'Image', 'Icon or drawing': 'Icon ya drawing', 'The browser tab icon': 'Browser tab ka icon', 'Data or settings': 'Data ya settings',
  "The backend's front door: takes messages from the browser": 'Backend ka darwaza: browser ke messages leta hai', "The steps and rules of the app's work": 'App ke kaam ke steps aur niyam', 'The main things the app is about': 'App jin cheezon ke baare mein hai', 'Talks to the database and other outside services': 'Database aur bahar ki services se baat karta hai',
  'Takes messages from the browser': 'Browser ke messages leta hai', 'Does the real work': 'Asli kaam karta hai', 'Loads and saves data in the database': 'Database se data laata aur save karta hai', 'The door to the database': 'Database ka darwaza', 'Calls an external service': 'Bahar ki service se baat karta hai', 'Runs before and after every message': 'Har message se pehle aur baad mein chalta hai', 'Checks the code': 'Code ki checking karta hai', 'The shape of data going in and out': 'Andar-bahar jaane wale data ka dhaancha',
  'A promise: what this service can do': 'Ek vaada: ye service kya kar sakti hai', 'Has these functions': 'Isme ye functions hain',

  // Difficult words
  'What you see on the screen': 'Jo aapko screen par dikhta hai', 'The shop counter': 'Dukaan ka counter', 'Chrome or Edge, where the app page opens': 'Chrome ya Edge, jahan app ka page khulta hai', 'The customer at the counter': 'Counter par khada customer', 'The part of the app you cannot see': 'App ka wo hissa jo dikhta nahi', 'The room behind the counter': 'Counter ke peeche ka kamra',
  'A message from the frontend to the backend': 'Frontend se backend ko jaane wala message', 'A slip passed from the counter to the back': 'Counter se peeche bheji gayi parchi', 'One message from the browser and its whole journey': 'Browser ka ek message aur uska poora safar', 'One slip': 'Ek parchi', 'The address the message goes to': 'Message jis pate par jaata hai', 'The name written on the slip': 'Parchi par likha naam', 'Code that takes and checks messages': 'Messages lene aur check karne wala code', 'Reception': 'Reception', 'The worker in the back': 'Peeche kaam karne wala',
  'A piece of code that does one job': 'Code ka tukda jo ek kaam karta hai', 'One task of a worker': 'Kaam karne wale ka ek kaam', 'Where data is kept for good': 'Jahan data hamesha ke liye rakha jaata hai', 'The ledger': 'Khaata-bahi', 'The app diary: what happened and when': 'App ki diary: kab kya hua', 'The shop diary': 'Dukaan ki diary', 'Read or fetch something': 'Kuch padhna ya mangwana', '"Please show me the list"': '"Zara list dikhana"', 'Send new data or ask for work': 'Naya data bhejna ya kaam karwana', '"Please write down this order"': '"Ye order likh lo"',
  'Change saved data': 'Save kiya data badalna', '"Make it 3 instead of 2"': '"2 ki jagah 3 kar do"', 'Change one part of saved data': 'Save kiye data ka ek hissa badalna', '"Just correct the name"': '"Bas naam theek kar do"', 'Remove something': 'Kuch hatana', '"Cancel my order"': '"Mera order cancel kar do"', 'It worked': 'Kaam ho gaya', 'Done': 'Ho gaya', 'The data sent was not valid': 'Bheja hua data sahi nahi tha', 'The slip is filled in wrong': 'Parchi galat bhari hai', 'Not logged in': 'Login nahi hai', 'Tell us your name first': 'Pehle apna naam batao',
  'No permission': 'Permission nahi hai', 'Staff only': 'Sirf staff ke liye', 'What was asked for was not found': 'Jo maanga tha wo nahi mila', 'We do not sell that here': 'Ye hum yahan nahi bechte', 'Something went wrong inside the server': 'Server ke andar kuch gadbad hui', 'Something broke in the back': 'Peeche kuch toot gaya',
}

const doing = '(reads|adds a new row to|saves a change in|removes something from|counts what is in|checks if there is something in|searches|read|added a new row to|saved a change in|removed something from|counted what is in|checked if there is something in|searched)'
const quoted = '("[^"]*"(?:(?:, | and )"[^"]*")*(?: and \\d+ more tables)?)'
const tableWork = new RegExp(`(?:^|, | and )${doing} ${quoted}(?: by ([\\w ]+?))?(?=, | and |$)`, 'g')
const inTables: Record<string, string> = {
  'reads': 'padhta hai', 'adds a new row to': 'mein nayi row jodta hai', 'saves a change in': 'mein badlaav save karta hai', 'removes something from': 'se kuch hatata hai', 'counts what is in': 'ki ginti karta hai', 'checks if there is something in': 'mein kuch hai ya nahi, check karta hai', 'searches': 'mein dhoondhta hai',
  'read': 'padha', 'added a new row to': 'mein nayi row jodi', 'saved a change in': 'mein badlaav save kiya', 'removed something from': 'se kuch hataya', 'counted what is in': 'ki ginti ki', 'checked if there is something in': 'mein kuch hai ya nahi, check kiya', 'searched': 'mein dhoondha',
  'read data from': 'se data padha', 'added new data to': 'mein naya data joda', 'changed data in': 'mein data badla', 'removed data from': 'se data hataya', 'counted rows in': 'ki rows gini', 'checked if something exists in': 'mein kuch hai ya nahi, check kiya',
}

/** 'reads "orders" and saves a change in "stock"' for a sentence about tables. Null if it is about something else. */
function tables(text: string): string | null {
  let end = 0
  const parts = [...text.matchAll(tableWork)].map((m) => {
    if (m.index === end) end += m[0].length
    const list = m[2].replace(/ and (\d+) more tables$/, ' aur baaki $1 tables').replaceAll(' and ', ' aur ')
    return m[3] ? `${list} mein ${m[3].replace(/^its /, '')} se ${m[1] === 'searched' ? 'dhoondha' : 'dhoondhta hai'}` : `${list} ${inTables[m[1]]}`
  })
  return parts.length > 0 && end === text.length ? parts.join(' aur ') : null
}

/** 'read data from the tables A, B and 3 more' with the real table names. */
function realTables(text: string): string | null {
  const parts = text.split(/(?:, | and )(?=(?:read data from|added new data to|changed data in|removed data from|counted rows in|checked if something exists in) )/)
  const hindi = parts.map((p) => {
    const m = p.match(/^(read data from|added new data to|changed data in|removed data from|counted rows in|checked if something exists in) the (?:tables (.+)|(\S+) table)$/)
    return m && (m[2] ? `${names(m[2])} tables ${inTables[m[1]]}` : `${m[3]} table ${inTables[m[1]]}`)
  })
  return hindi.every((h) => h) ? hindi.join(', aur ') : null
}

const details = (text: string) =>
  text.replace(', only the ones that match', ', sirf jo match kare').replace(', in order', ', line se').replace(', in groups', ', groups mein').replace(', only a part of it', ', sirf ek hissa').replace(/, together with (.+)$/, (_, m: string) => `, saath mein ${m.replaceAll(' and ', ' aur ')}`)

/** Splits ", only the ones that match" and the like from the thing itself. */
function thingWithDetails(text: string): [string, string] {
  const at = text.search(/, (only the ones that match|in order|in groups|only a part of it|together with )/)
  return at < 0 ? [thing(text), ''] : [thing(text.slice(0, at)), details(text.slice(at))]
}

const list: [string, (what: string) => string][] = [
  ['Gets a list of', (w) => `${w} ki list laata hai`], ['Makes a lookup list from', (w) => `${w} se dhoondhne wali list banata hai`], ['Makes a list without repeats from', (w) => `${w} se bina dohraav ki list banata hai`],
  ['Finds the first one in', (w) => `${w} mein pehla dhoondhta hai`], ['Finds the one in', (w) => `${w} mein wo ek dhoondhta hai`], ['Finds the last one in', (w) => `${w} mein aakhri dhoondhta hai`],
  ['Checks if there is anything in', (w) => `check karta hai ki ${w} mein kuch hai`], ['Checks all of', (w) => `${w} ke sabko check karta hai`], ['Counts', (w) => `${w} ki ginti karta hai`], ['Adds up', (w) => `${w} ka total karta hai`],
  ['Finds the highest in', (w) => `${w} mein sabse bada dhoondhta hai`], ['Finds the lowest in', (w) => `${w} mein sabse chhota dhoondhta hai`], ['Finds the average of', (w) => `${w} ka average nikaalta hai`],
  ['Changes data in the database:', (w) => `database mein data badalta hai: ${w}`], ['Removes data from the database:', (w) => `database se data hatata hai: ${w}`], ['Prepares', (w) => `${w} taiyaar karta hai`],
]

type Rule = [RegExp, (...parts: string[]) => string | null]

const all = (text: string) => sentence(text) ?? text
const upper = (text: string) => text.charAt(0).toUpperCase() + text.slice(1)
const lower = (text: string) => text.charAt(0).toLowerCase() + text.slice(1)
/** A sentence inside another one, such as "it stops with an error." after "If ..., ". */
const inner = (text: string) => {
  const hindi = sentence(upper(text))
  return hindi && lower(hindi)
}
const given = (who: string) => who.replace(/ and (\d+) more$/, ' aur baaki $1').replace(' and ', ' aur ')

const rules: Rule[] = [
  // Steps
  [/^The page asks the backend: (.+)\.$/, (j) => job(j, 'do') && `Page backend se kehta hai: ${job(j, 'do')}.`],
  [/^(\S+) takes the message and gives the job to (.+)\.$/, (a, b) => `${a} message leta hai aur kaam ${given(b)} ko deta hai.`],
  [/^(\S+) takes the message and does the job: (.+)\.$/, (a, b) => `${a} message leta hai aur khud kaam karta hai: ${job(b, 'to') ?? b}.`],
  [/^(\S+|The backend) asks an external service: (.+)\.$/, (a, b) => `${a === 'The backend' ? 'Backend' : a} bahar ki service se madad leta hai: ${b}.`],
  [/^(\S+) starts to work by itself\.$/, (a) => `${a} apne aap kaam shuru karta hai.`],
  [/^(\S+|The backend) uses the database\.$/, (a) => `${a === 'The backend' ? 'Backend' : a} database use karta hai.`],
  [/^(\S+|The backend) does one more thing: (.+)\.$/, (a, b) => `${a === 'The backend' ? 'Backend' : a} ek aur kaam karta hai: ${b}.`],
  [/^(\S+|The backend) ([a-z](?:(?!\. ).)*)\.$/, (a, b) => {
    if (/^(If|Asks|Uses|Keeps|Gets|Makes|Sends|Sets|Adds|Removes|Finds|Stops|Takes|Checks|Prepares|Counts|Changes|Hands|Reads|Writes|Looks|Marks|Saves|Then|When|Only|For|It|Puts|Undoes)$/.test(a)) return null
    const done = tables(b) ?? job(b, 'does')
    return done && `${a === 'The backend' ? 'Backend' : a} ${done}.`
  }],
  [/^It did this (\d+) times\.(?: (.+))?$/, (n, more) => `Ye kaam ${n} baar kiya.${more ? ` ${all(more)}` : ''}`],
  [/^(.+) It tried this (\d+) times\.$/, (a, n) => `${all(a)} Isne ${n} baar koshish ki.`],
  [/^It sends: (.+)\.$/, (a) => `Ye bhejta hai: ${names(a)}.`],
  [/^It gets back: (.+)\.$/, (a) => `Ye wapas milta hai: ${names(a)}.`],
  [/^It gives back: (.+)\.$/, (a) => `Ye wapas deta hai: ${names(a)}.`],
  [/^The first time it gave back: (.+)\.$/, (a) => `Pehli baar ye wapas diya: ${names(a)}.`],
  [/^It answered (\d+)\.$/, (a) => `Usne ${a} jawab diya.`],
  [/^It took (.+)\.$/, (a) => `${a.replace(/(second|minute|hour)s\b/g, '$1').replace(' and ', ' aur ')} lage.`],
  [/^The (first )?result: a list of (\d+)\.$/, (f, n) => `${f ? 'Pehla result' : 'Result'}: ${n} cheezon ki list.`],
  [/^The first result: (.+)$/, (a) => `Pehla r${all(`The result: ${a}`).slice(1)}`],
  [/^The result: it did not work, (.+)\.$/, (a) => `Result: kaam nahi hua, ${a}.`],
  [/^The result: (.+)\.$/, (a) => `Result: ${a}.`],
  [/^It went wrong here: (.+)$/, (a) => `Gadbad yahin hui: ${all(a)}`],

  // Details of a step
  [/^The browser sent a (\S+) request: (.+)$/, (a, b) => `Browser ne ${a} request bheji: ${b}`],
  [/^(\S+) took the message and ran (\S+)$/, (a, b) => `${a} ne message liya aur ${b} chalaya`],
  [/^The (\S+) function of (\S+) ran$/, (a, b) => `${b} ka ${a} function chala`],
  [/^The app (asked for something from|checked if something exists at|sent something to|saved something at|removed something from) an external service: (.+)$/, (a, b) => {
    const did: Record<string, string> = { 'asked for something from': 'se kuch maanga', 'checked if something exists at': 'par kuch hai ya nahi, check kiya', 'sent something to': 'ko kuch bheja', 'saved something at': 'par kuch save kiya', 'removed something from': 'se kuch hataya' }
    return `App ne bahar ki service ${did[a]}: ${b}`
  }],
  [/^The app (.+)$/, (a) => realTables(a) && `App ne ${realTables(a)}`],
  [/^(\S+) did work in the background$/, (a) => `${a} ne background mein kaam kiya`],
  [/^Something ran inside the app: (.+)$/, (a) => `App ke andar kuch chala: ${a}`],
  [/^The answer (\d+) came back: (.+)$/, (a, b) => `Jawab ${a} aaya: ${all(b)}`],
  [/^(\d+) means: (.+?)(\.?)$/, (a, b, dot) => `${a} ka matlab: ${all(b)}${dot}`],
  [/^Something was edited on the page and has to be saved\. This kind of message is called (\S+)\.$/, (a) => `Page par kuch badla gaya aur use save karna hai. Aise message ko ${a} kehte hain.`],
  [/^Every message has an address, called a URL\. The address (\S+) belongs to this function\.$/, (a) => `Har message ka ek pata hota hai, jise URL kehte hain. ${a} pata isi function ka hai.`],
  [/^(.+) needed something from an external service\.$/, (a) => `${who(a)} ko bahar ki service se kuch chahiye tha.`],
  [/^(.+) needed to read or save data\.$/, (a) => `${who(a)} ko data padhna ya save karna tha.`],
  [/^(.+) asked for it\.$/, (a) => `${who(a)} ne ye kaam maanga.`],
  [/^(\S+) was not found in this folder\. Did you choose the right project folder\?$/, (a) => `${a} is folder mein nahi mila. Kya aapne sahi project folder chuna hai?`],
  [/^(\S+) is not written here\. It comes ready-made from a library\.$/, (a) => `${a} yahan nahi likha hai. Ye ek library se bana-banaya aata hai.`],
  [/^This happened while (\S+) was running\. Not sure which line\.$/, (a) => `Ye tab hua jab ${a} chal raha tha. Kaunsi line, ye pakka nahi.`],
  [/^(\d+) functions have this name\. Not sure which one ran\.$/, (a) => `Is naam ke ${a} functions hain. Kaunsa chala, ye pakka nahi.`],
  [/^Found by searching the code for this URL, so it is a guess\.(?: The URL also appears in (\d+) other place\(s\)\.)?$/, (n) => `Code mein ye URL dhoondhkar mila, isliye ye andaaza hai.${n ? ` Ye URL ${n} aur jagah bhi hai.` : ''}`],
  [/^Showing the first (\d+) lines\.$/, (n) => `Pehli ${n} lines dikh rahi hain.`],
  [/^Port (\d+) is in use\. Stop your backend first, then try again\.$/, (n) => `Port ${n} pehle se use ho raha hai. Pehle apna backend band karo, phir dobara try karo.`],

  [/^and (\d+) more$/, (n) => `aur baaki ${n}`],
  [/^([\d.]+) seconds$/, (n) => `${n} second`],

  // What happened this time
  [/^It read from the database (\d+) times\.$/, (n) => `Database se ${n} baar padha.`],
  [/^It (.+)\.$/, (a) => tables(a) && `${upper(tables(a)!)}.`],
  [/^(\d+) times\.$/, (n) => `${n} baar.`],
  [/^Not this time\. The (.+) is "(.+)"\.$/, (a, b) => `Is baar nahi. ${upper(a)} "${b}" hai.`],

  // What the backend does. The text in quotes belongs to the user's app and stays as it is.
  [/^Checks if it can go on\. If not, it stops and says: (".+")$/, (a) => `Check karta hai ki aage badh sakte hain. Nahi to ruk jaata hai aur kehta hai: ${a}`],
  [/^Checks if (.+) is filled in\. If not, it stops: (.+)\.$/, (a, b) => `Check karta hai ki ${thing(a)} bhara hua hai. Nahi to ruk jaata hai: ${thing(b)}.`],
  [/^Checks something: (.+) If it is not right, it stops: (.+)\.$/, (a, b) => `Ek cheez check karta hai: ${a} Sahi na ho to ruk jaata hai: ${thing(b)}.`],
  [/^Checks one more thing\. If it is not right, it stops: (.+)\.$/, (a) => `Ek aur cheez check karta hai. Sahi na ho to ruk jaata hai: ${thing(a)}.`],
  [/^Stops if (.+): (.+)\.$/, (a, b) => `Agar ${condition(a)}, to ruk jaata hai: ${thing(b)}.`],
  [/^Only if (.+):$/, (a) => `Sirf tab, jab ${condition(a)}:`],
  [/^For every one of (.+):$/, (a) => `${upper(thing(a))} mein se har ek ke liye:`],
  [/^Then it does (\d+) more small things\. You can see them in the code\.$/, (n) => `Phir ${n} aur chhote kaam karta hai. Code mein dekh sakte ho.`],
  [/^Writes down the time in "(.+)"\.$/, (a) => `"${a}" mein time note karta hai.`],
  [/^Marks it as not (.+)\.$/, (a) => `Likh deta hai ki ye ${a} nahi hai.`],
  [/^Marks it as (.+)\.$/, (a) => `Likh deta hai ki ye ${a} hai.`],
  [/^Changes the (.+) to (.+)\.$/, (a, b) => `${upper(a)} ko badalkar ${thing(b)} karta hai.`],
  [/^Changes (.+) in the database\.$/, (a) => `Database mein ${thing(a)} badalta hai.`],
  [/^Removes (.+) from the database\.$/, (a) => `Database se ${a === 'something' ? 'kuch' : thing(a)} hatata hai.`],
  [/^Adds something new to (.+)\.$/, (a) => `${upper(thing(a))} mein kuch naya jodta hai.`],
  [/^Removes something from (.+)\.$/, (a) => `${upper(thing(a))} se kuch hatata hai.`],
  [/^Looks if there is something in (.+) in the database\.$/, (a) => `Dekhta hai ki database mein ${thing(a)} hain ya nahi.`],
  [/^Counts (.+) in the database\.$/, (a) => `Database mein ${thing(a)} ki ginti karta hai.`],
  [/^Finds one of the (.+) in the database\.$/, (a) => `Database mein ${a} mein se ek dhoondhta hai.`],
  [/^Reads (.+) from the database\.$/, (a) => `Database se ${thing(a)} padhta hai.`],
  [/^Asks "([^"]+)" to (.+?)(?:: (".+"))?\.$/, (a, b, c) => {
    const work = b.match(/^do the job "(.+?)"(, together with .+)?$/)
    const [plain, more] = work ? [work[1], work[2] ?? ''] : splitMore(b)
    return job(plain, 'of') && `"${a}" ko ${job(plain, 'of')} ke liye kehta hai${c ? `: ${c}` : details(more)}.`
  }],

  // The code
  [/^For every (.+?) in (.+), do this:$/, (a, b) => `${upper(thing(b))} ke har ${a} ke liye ye karo:`],
  [/^Keep repeating this as long as (.+):$/, (a) => `Jab tak ${condition(a)}, tab tak ye karte raho:`],
  [/^If something breaks above(?: \((.+)\))?, do this instead:$/, (a) => `Agar upar kuch toot jaye${a ? ` (${a})` : ''}, to uski jagah ye karo:`],
  [/^Look at (.+) and pick the part that fits:$/, (a) => `${upper(thing(a))} dekho aur jo hissa match ho use chuno:`],
  [/^When it is (.+):$/, (a) => `Jab wo ${thing(a)} ho:`],
  [/^(Otherwise, if|If) (.+), do this:$/, (a, b) => `${a === 'If' ? 'Agar' : 'Warna agar'} ${condition(b)}, to ye karo:`],
  [/^If (.+) is empty, fills it with (.+)\.$/, (a, b) => `Agar ${thing(a)} khaali hai, to usme ${thing(b)} bharta hai.`],
  [/^If (.+) is not empty, copies it to (.+)\.$/, (a, b) => `Agar ${thing(a)} khaali nahi hai, to use ${thing(b)} mein copy karta hai.`],
  [/^If (.+), "([^"]+)" is (.+)\. If not, it is (.+)\.$/, (a, b, c, d) => `Agar ${condition(a)}, to "${b}" ${thing(c)} hai. Nahi to ${thing(d)} hai.`],
  [/^If (.+), sends back (.+)\. If not, sends back (.+)\.$/, (a, b, c) => `Agar ${condition(a)}, to ${thing(b)} wapas bhejta hai. Nahi to ${thing(c)} wapas bhejta hai.`],
  [/^(Otherwise, if|If) (.+?), it (.+)$/, (a, b, c) => inner(c) && `${a === 'If' ? 'Agar' : 'Warna agar'} ${condition(b)}, to ${inner(c)}`],
  [/^If there is nothing, it stops with an error(?:: (.+))?\.$/, (a) => `Kuch na mile to error dekar ruk jaata hai${a ? `: ${a}` : ''}.`],
  [/^Stops with an error(?:: (.+))?\.$/, (a) => `Error dekar ruk jaata hai${a ? `: ${a}` : ''}.`],
  [/^Stops here and says: (.+)\.$/, (a) => `Yahin rukta hai aur kehta hai: ${thing(a)}.`],
  [/^Hands over (.+), one at a time\.$/, (a) => `${upper(thing(a))} ek ek karke deta hai.`],
  [/^Checks if (.+)\. Keeps yes or no as "(.+)"\.$/, (a, b) => `Check karta hai ki ${condition(a)}. Haan ya nahi ko "${b}" naam se yaad rakhta hai.`],
  [/^Keeps the answer as "(.+)"\.$/, (a) => `Jawab ko "${a}" naam se yaad rakhta hai.`],
  [/^Puts the answer in (.+)\.$/, (a) => `Jawab ko ${thing(a)} mein rakhta hai.`],
  [/^Takes ((?:(?!\. ).)+) away from ((?:(?!\. ).)+)\.$/, (a, b) => `${upper(thing(b))} mein se ${thing(a)} ghatata hai.`],
  [/^Takes the parts out of (.+)\.$/, (a) => `${upper(thing(a))} ke hisse alag karta hai.`],
  [/^Makes a new (.+) and calls it "(.+)"\.$/, (a, b) => `Naya ${a} banata hai aur uska naam "${b}" rakhta hai.`],
  [/^Prepares "(.+)"\.$/, (a) => `"${a}" taiyaar karta hai.`],
  [/^Gets "(.+)" ready\.$/, (a) => `"${a}" taiyaar karta hai.`],
  [/^Sends back yes or no: (.+)\.$/, (a) => `Haan ya nahi wapas bhejta hai: ${condition(a)}.`],
  [/^Makes sure (.+) is there\.$/, (a) => `Pakka karta hai ki ${thing(a)} maujood hai.`],
  // From here on one full stop is the end. A text with more sentences is split first.
  [/^Sends back ((?:(?!\. ).)+)\.$/, (a) => `${upper(thing(a))} wapas bhejta hai.`],
  [/^Keeps ((?:(?!\. ).)+) as "([^"]+)"\.$/, (a, b) => `${upper(thing(a))} ko "${b}" naam se yaad rakhta hai.`],
  [/^Sets ((?:(?!\. ).)+?) to ((?:(?!\. ).)+)\.$/, (a, b) => `${upper(thing(a))} ko ${thing(b)} karta hai.`],
  [/^Adds ((?:(?!\. ).)+) to ((?:(?!\. ).)+)\.$/, (a, b) => `${upper(thing(b))} mein ${thing(a)} jodta hai.`],
  [/^Removes ((?:(?!\. ).)+) from ((?:(?!\. ).)+)\.$/, (a, b) => `${upper(thing(b))} se ${thing(a)} hatata hai.`],
  [/^((?:(?!\. ).)+), then gives the answer to (\S+)\.$/, (a, b) => sentence(`${a}.`) && `${sentence(`${a}.`)!.slice(0, -1)}, phir jawab ${b} ko deta hai.`],
  [/^Uses its helper ([^\s,.]+)(?: to ((?:(?!\. ).)+?))?(, together with (?:(?!\. ).)+)?\.$/, (a, b, more) => {
    const work = b ? job(b, 'of') : ''
    return work === null ? null : `${work ? `${upper(work)} ke liye a` : 'A'}pne helper ${a} ki madad leta hai${details(more ?? '')}.`
  }],
  [/^Uses ([^\s,.]+)(, together with (?:(?!\. ).)+)?\.$/, (a, more) => `${a} use karta hai${details(more ?? '')}.`],
  [/^Asks ((?:(?!\. ).)+?) to do the job "([^"]+)"(, together with (?:(?!\. ).)+)?\.$/, (a, b, more) => job(b, 'of') && `${upper(thing(a))} ko ${job(b, 'of')} ke liye kehta hai${details(more ?? '')}.`],
  [/^Asks ((?:(?!\. ).)+?) to ((?:(?!\. ).)+)\.$/, (a, b) => {
    const [plain, more] = splitMore(b)
    return job(plain, 'of') && `${upper(thing(a))} ko ${job(plain, 'of')} ke liye kehta hai${details(more)}.`
  }],
  [/^((?:(?!\. ).)+)\.$/, (a) => {
    const start = list.find(([words]) => a.startsWith(`${words} `))
    if (!start) return null
    const [what, more] = thingWithDetails(a.slice(start[0].length + 1))
    return `${upper(start[1](what))}${more}.`
  }],
  [/^([A-Z](?:(?!\. ).)+)\.$/, (a) => {
    const [plain, more] = splitMore(lower(a))
    const done = job(plain, 'does')
    return done && `${upper(done)}${details(more)}.`
  }],
]

/** What a file is for. A comment from a developer can stand there too, so only these few patterns count. */
const fileRules: Rule[] = [
  [/^(\d+) file\(s\), not sure what it is for$/, (n) => `${n} file, pakka nahi ki kis kaam ki`],
  [/^The shape of (\S+): what it contains$/, (a) => `${a} ka dhaancha: isme kya hota hai`],
  [/^(.+?): (\w+(?:, \w+)*)$/, (a, b) => (a in same ? `${same[a]}: ${b}` : null)],
]

function splitMore(text: string): [string, string] {
  const at = text.search(/, (together with|only the ones that match|in order|in groups|only a part of it)/)
  return at < 0 ? [text, ''] : [text.slice(0, at), text.slice(at)]
}

function who(name: string) {
  return name === 'The backend' ? 'Backend' : name === 'The app' ? 'App' : name
}

/** "user ka naam ko" is wrong Hindi: "ka" becomes "ke" when a small word such as "ko" comes after it. */
const bend = (text: string) =>
  text
    .replace(/ ka (?=(?:(?! (?:ka|ki|ke|ko|mein|se|abhi|hai|hain|aur|ya|to) )[^.,:])+ (?:ka|ki|ke|ko|mein|se) )/g, ' ke ')
    .replace(/\b([Nn])aya (?=(?:(?! (?:ka|ki|ke|ko|mein|se|banata|hai|aur|jodta) )[^.,:])+ (?:ka|ki|ke|ko|mein|se) )/g, '$1aye ')

/** Roman Hindi for a sentence that Code Visual wrote. Null if it is not one of them, such as a note from a developer. */
export function sentence(text: string): string | null {
  return fixedSentence(text) ?? ruleSentence(text)
}

/** The same for a place where a developer's own words can stand. Those must not be mistaken for our sentences. */
export function fixedSentence(text: string): string | null {
  if (Object.hasOwn(same, text)) return same[text]
  return firstMatch(fileRules, text)
}

function firstMatch(list: Rule[], text: string): string | null {
  for (const [pattern, write] of list) {
    const match = text.match(pattern)
    const hindi = match && write(...match.slice(1))
    if (hindi) return bend(hindi)
  }
  return null
}

function ruleSentence(text: string): string | null {
  const known = firstMatch(rules, text)
  if (known) return known
  // Several sentences: all of them must be known, so the text never mixes two languages.
  const parts = text.split(/(?<=\.) (?=[A-Z])/)
  if (parts.length < 2) return null
  const hindi = parts.map(sentence)
  return hindi.every((h) => h !== null) ? hindi.join(' ') : null
}

/** The title of an action: "Get the dashboard summary" becomes "Dashboard summary laana". */
export function title(text: string): string {
  const background = text.match(/^Background work: (.+)$/)
  if (background) return `Background ka kaam: ${background[1]}`
  const hindi = /^[A-Z]+ \//.test(text) ? null : job(lower(text), 'to')
  return hindi ? upper(hindi) : text
}
