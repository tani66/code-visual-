import assert from 'node:assert/strict'
import { test } from 'node:test'
import { inEnglishLetters } from './roman/letters.ts'
import { inHindi } from './roman/notes.ts'
import { fixedSentence, sentence, title } from './roman/sentences.ts'

const says = (english: string, hindi: string | null) => assert.equal(sentence(english), hindi)

test('the steps are in Roman Hindi and real names stay', () => {
  says('The page asks the backend: save the order.', 'Page backend se kehta hai: order save karo.')
  says('OrderController takes the message and gives the job to OrderService.', 'OrderController message leta hai aur kaam OrderService ko deta hai.')
  says('OrderService reads "orders" and saves a change in "stock".', 'OrderService "orders" padhta hai aur "stock" mein badlaav save karta hai.')
  says('It gives back: id, name and 3 more.', 'Ye wapas deta hai: id, name aur baaki 3.')
  says('It took 1 minute and 12 seconds.', '1 minute aur 12 second lage.')
})

test('several sentences and conditions', () => {
  says('Asks order service to get the order. Keeps the answer as "order".', 'Order service ko order laane ke liye kehta hai. Jawab ko "order" naam se yaad rakhta hai.')
  says('If order is empty, it stops with an error.', 'Agar order khaali hai, to error dekar ruk jaata hai.')
  says('Keeps name of user as "name".', 'User ke name ko "name" naam se yaad rakhta hai.')
})

test('the message of the app in quotes is not changed', () => {
  says('Checks if it can go on. If not, it stops and says: "Not enough stock."', 'Check karta hai ki aage badh sakte hain. Nahi to ruk jaata hai aur kehta hai: "Not enough stock."')
})

test('a text that is not known is not half translated', () => {
  says('This is a note that a developer wrote.', null)
  says('Kept short on purpose. It worked.', null)
  says('toString', null)
})

test('a comment that looks like one of our sentences is left to the translator', () => {
  says('Permanently removes old orders by date. Admin only.', null)
  assert.equal(fixedSentence('Removes old orders from the archive.'), null)
  assert.equal(fixedSentence('2 file(s), not sure what it is for'), '2 file, pakka nahi ki kis kaam ki')
  assert.equal(fixedSentence('Takes messages from the browser: List, Get'), 'Browser ke messages leta hai: List, Get')
})

test('Python code', () => {
  says('order_service.py takes the message and gives the job to receipts.py.', 'order_service.py message leta hai aur kaam receipts.py ko deta hai.')
  says('Takes quantity away from left of stock.', 'Stock ke left mein se quantity ghatata hai.')
  says('Removes something from the database.', 'Database se kuch hatata hai.')
  says('list is not written here. It comes ready-made from a library.', 'list yahan nahi likha hai. Ye ek library se bana-banaya aata hai.')
  assert.equal(fixedSentence('Has these functions: list_orders, pay_order'), 'Isme ye functions hain: list_orders, pay_order')
})

test('titles', () => {
  assert.equal(title('Save the orders'), 'Orders save karna')
  assert.equal(title('Background work: picture'), 'Background ka kaam: picture')
  assert.equal(title('GET /api/orders'), 'GET /api/orders')
})

test('Hindi letters become English letters', () => {
  assert.equal(inEnglishLetters('यह पेज सेव करता है।'), 'Ye page save karta hai.')
  assert.equal(inEnglishLetters('मित्र व्यस्त है'), 'Mitra vyast hai')
})

test('names from the code are hidden from the translator and come back', async () => {
  const seen: string[] = []
  const translate = async (text: string) => (seen.push(text), 'X1 को X2 से पढ़ता है।')
  assert.equal(await inHindi('Reads OrderService from ORDER_TABLE.', { translate }), 'OrderService ko ORDER_TABLE se padhta hai.')
  assert.deepEqual(seen, ['Reads X1 from X2.'])
})
