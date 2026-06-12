import { Html, Head, Main, NextScript } from "next/document";

// Origin hosta, z którego plugin ładuje SDK i style. Domyślnie backend Java (8080);
// nadpisywany przez NEXT_PUBLIC_HOST_ORIGIN (start-dev.sh ustawia wg backendu, np. 8081 = .NET).
const HOST_ORIGIN = process.env.NEXT_PUBLIC_HOST_ORIGIN ?? "http://localhost:8080";

export default function Document() {
  return (
    <Html lang="en">
      <Head>
        <script src={`${HOST_ORIGIN}/assets/plugin-sdk.js`} />
        <link rel="stylesheet" href={`${HOST_ORIGIN}/assets/plugin-ui.css`} />
      </Head>
      <body>
        <Main />
        <NextScript />
      </body>
    </Html>
  );
}
