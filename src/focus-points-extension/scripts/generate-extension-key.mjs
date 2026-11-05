// Generuje parę RSA 2048 dającą stałe ID rozszerzenia.
// Klucz prywatny trafia do extension-key.pem (ignorowany przez Git). Nie nadpisuje istniejącego klucza.
import { createHash, createPublicKey, generateKeyPairSync } from 'node:crypto';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';

const keyPath = new URL('../extension-key.pem', import.meta.url);

if (!existsSync(keyPath)) {
  const { privateKey } = generateKeyPairSync('rsa', { modulusLength: 2048 });
  writeFileSync(keyPath, privateKey.export({ type: 'pkcs8', format: 'pem' }), { mode: 0o600 });
}

const publicDer = createPublicKey(readFileSync(keyPath)).export({ type: 'spki', format: 'der' });

// ID rozszerzenia: pierwsze 32 znaki hex SHA-256 klucza publicznego, zmapowane na a–p.
const extensionId = createHash('sha256')
  .update(publicDer)
  .digest('hex')
  .slice(0, 32)
  .replace(/[0-9a-f]/g, (c) => String.fromCharCode('a'.charCodeAt(0) + parseInt(c, 16)));

console.log(`manifest.key: ${publicDer.toString('base64')}`);
console.log(`extension id: ${extensionId}`);
