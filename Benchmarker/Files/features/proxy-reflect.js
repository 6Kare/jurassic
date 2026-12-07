// Proxy traps (get, set, has, deleteProperty, ownKeys, apply) and Reflect.
function run() {
    let total = 0, reads = 0;
    const target = { a: 1, b: 2 };
    const logged = new Proxy(target, {
        get(t, key, receiver) { reads++; return Reflect.get(t, key, receiver); },
        set(t, key, value, receiver) { return Reflect.set(t, key, value * 2, receiver); },
        has(t, key) { return key.startsWith('a') || Reflect.has(t, key); },
        deleteProperty(t, key) { return Reflect.deleteProperty(t, key); },
        ownKeys(t) { return Reflect.ownKeys(t).concat(['extra']); },
        getOwnPropertyDescriptor(t, key) { return key === 'extra' ? { value: 0, enumerable: true, configurable: true } : Reflect.getOwnPropertyDescriptor(t, key); },
    });
    const fn = new Proxy(function (x) { return x + 1; }, { apply(t, thisArg, args) { return Reflect.apply(t, thisArg, args) * 2; } });
    for (let i = 0; i < 50000; i++) {
        logged.c = i;
        total += logged.a + logged.c + fn(i % 10);
        if ('anything' in logged) total += 1;
        if (i % 10 === 0) { total += Object.keys(logged).length; delete logged.c; }
        total += Reflect.ownKeys(target).length + (Reflect.has(target, 'a') ? 1 : 0);
    }
    return [total, reads];
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "[2500815000,100000]")
        throw new Error('wrong result: ' + actual);
}
