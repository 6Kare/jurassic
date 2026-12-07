// Private fields, private methods and accessors, static blocks, `#x in obj`.
class Account {
    #balance = 0;
    #history = 0;
    static #count;
    static { Account.#count = 0; }
    constructor(initial) { this.#balance = initial; Account.#count++; }
    #record() { this.#history++; }
    get #doubled() { return this.#balance * 2; }
    deposit(amount) { this.#balance += amount; this.#record(); return this; }
    get balance() { return this.#balance; }
    get report() { return this.#doubled + this.#history; }
    static isAccount(o) { return #balance in o; }
    static get count() { return Account.#count; }
}
function run() {
    let total = 0;
    for (let i = 0; i < 50000; i++) {
        const a = new Account(i % 10);
        a.deposit(1).deposit(2);
        total += a.balance + a.report;
        if (!Account.isAccount(a) || Account.isAccount({})) throw new Error('brand check');
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "1225000")
        throw new Error('wrong result: ' + actual);
}
