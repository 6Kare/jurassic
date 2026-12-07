// throw/catch/finally, Error objects and subclasses, cause, AggregateError, optional catch binding.
class ValidationError extends Error {
    constructor(field) { super('invalid ' + field, { cause: field }); this.name = 'ValidationError'; }
}
function validate(i) { if (i % 3 === 0) throw new ValidationError('f' + i); return i; }
function run() {
    let total = 0, finallies = 0;
    for (let i = 0; i < 20000; i++) {
        try {
            total += validate(i);
        } catch (e) {
            if (e instanceof ValidationError) total += e.cause.length + e.message.length;
        } finally {
            finallies++;
        }
        try { null.x; } catch { total += 1; }
        if (i % 100 === 0) {
            try { throw new AggregateError([new TypeError('a'), new RangeError('b')], 'many'); }
            catch (e) { total += e.errors.length; }
        }
    }
    return [total, finallies];
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "[133472995,20000]")
        throw new Error('wrong result: ' + actual);
}
