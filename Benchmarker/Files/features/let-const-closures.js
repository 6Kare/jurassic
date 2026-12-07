// let/const in loops (a new binding per iteration), closures and arrow functions.
function run() {
    let total = 0;
    for (let round = 0; round < 40; round++) {
        const fns = [];
        for (let i = 0; i < 1000; i++)
            fns.push(() => i * 2);
        for (const fn of fns)
            total += fn();
    }
    const adders = [];
    for (let i = 0; i < 1000; i++) {
        const k = i;
        adders.push(function (x) { return x + k; });
    }
    let s = 0;
    for (let j = 0; j < 100; j++)
        for (let i = 0; i < adders.length; i++)
            s = adders[i](s) % 1000003;
    const compose = (...fs) => x => fs.reduceRight((v, f) => f(v), x);
    const inc = x => x + 1, dbl = x => x * 2;
    let c = 0;
    for (let i = 0; i < 50000; i++)
        c = compose(inc, dbl)(i % 10) + c % 7;
    return [total, s, c];
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "[39960000,949853,25]")
        throw new Error('wrong result: ' + actual);
}
