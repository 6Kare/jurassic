// Symbols as property keys, well-known symbols (toPrimitive, toStringTag, hasInstance), Symbol.for.
const id = Symbol('id');
class Money {
    constructor(amount) { this.amount = amount; this[id] = amount % 10; }
    [Symbol.toPrimitive](hint) { return hint === 'string' ? '$' + this.amount : this.amount; }
    get [Symbol.toStringTag]() { return 'Money'; }
    static [Symbol.hasInstance](o) { return typeof o === 'object' && o !== null && 'amount' in o; }
}
function run() {
    let total = 0;
    for (let i = 0; i < 50000; i++) {
        const m = new Money(i);
        total += m + 1;
        total += m[id];
        if (i % 10 === 0) total += `${m}`.length + Object.prototype.toString.call(m).length;
        if ({ amount: 1 } instanceof Money) total += 1;
        if (Symbol.for('app.key') === Symbol.for('app.key')) total += 1;
        total += Object.getOwnPropertySymbols(m).length;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "1250498889")
        throw new Error('wrong result: ' + actual);
}
