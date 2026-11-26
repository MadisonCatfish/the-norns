import { getPayload } from 'payload'
import config from './payload.config'
import fs from 'fs'
import path from 'path'
import { toLexical } from './lib/lexical'

async function seed() {
  const payload = await getPayload({ config })

  console.log('--- Seeding Payload SQLite Database ---')

  // 1. Seed Admin User
  const existingUsers = await payload.find({
    collection: 'users',
    limit: 1,
  })

  // the first admin: its e-mail and password from the environment (.env), never written in the code
  const adminEmail = process.env.PAYLOAD_ADMIN_EMAIL
  const adminPassword = process.env.PAYLOAD_ADMIN_PASSWORD
  if (existingUsers.totalDocs === 0) {
    if (!adminEmail || !adminPassword) {
      console.log('! No admin user created: set PAYLOAD_ADMIN_EMAIL and PAYLOAD_ADMIN_PASSWORD in .env and seed again')
    } else {
      await payload.create({
        collection: 'users',
        data: { email: adminEmail, password: adminPassword, role: 'admin' },
      })
      console.log(`✓ Admin user created: ${adminEmail}`)
    }
  }

  // 2. Seed Releases
  const existingReleases = await payload.find({
    collection: 'releases',
    limit: 1,
  })

  if (existingReleases.totalDocs === 0) {
    await payload.create({
      collection: 'releases',
      data: {
        version: 'v1.5.0',
        isLatest: true,
        publishedAt: new Date().toISOString(),
        installerUrl: 'https://github.com/the-norns/the-norns/releases/download/v1.5.0/TheNorns-v1.5.0-Setup.exe',
        portableUrl: 'https://github.com/the-norns/the-norns/releases/download/v1.5.0/TheNorns-v1.5.0-Portable.zip',
        githubReleaseUrl: 'https://github.com/the-norns/the-norns/releases/tag/v1.5.0',
        changelog: toLexical('Major Release 1.5.0: Enhanced Vorton Arc telemetry, real-time ratting DPS tracker, zero-injection log monitor, instant dread alarms.'),
        _status: 'published',
      },
    })
    console.log('✓ Initial Release v1.5.0 seeded (published)')
  }

  // 4. Seed FAQ
  const existingFAQ = await payload.find({
    collection: 'faq',
    limit: 1,
  })

  if (existingFAQ.totalDocs === 0) {
    const faqs = [
      { question: 'Which Windows versions does it run on?', answer: toLexical('Windows 10 and 11. It needs .NET Framework 4.8, which Windows 10 and 11 already include.'), order: 1, _status: 'published' },
      { question: 'Does it need a server or an account?', answer: toLexical('No. It runs locally, with no account and no server component. The only network request is the optional update check.'), order: 2, _status: 'published' },
      { question: 'What does the update check send?', answer: toLexical("It asks GitHub for the latest release version. It sends no information about you or your game clients, beyond the normal request to GitHub's API."), order: 3, _status: 'published' },
      { question: 'How do I turn the update check off?', answer: toLexical('Settings -> General, or the "Check for updates at start" switch in the installer.'), order: 4, _status: 'published' },
      { question: 'Does it send keystrokes or clicks to the game?', answer: toLexical('No. The optional Carousel module (off by default) can bring a client window to the front and switch between clients with hotkeys. Nothing else sends input.'), order: 5, _status: 'published' },
      { question: 'Does it read game memory or inject code?', answer: toLexical('No. It reads the text logs in Documents\\EVE\\logs\\Gamelogs and the titles of the EVE windows. It does not inject DLLs or read process memory.'), order: 6, _status: 'published' },
      { question: 'Where are my settings and session data kept?', answer: toLexical('In %LOCALAPPDATA%\\The Norns. Installing or updating the app keeps them.'), order: 7, _status: 'published' },
      { question: 'Is it allowed on the official servers?', answer: toLexical("The app does not connect to any server. We cannot promise how CCP treats third-party tools, so read CCP's current policies before you use any tool."), order: 8, _status: 'published' },
      { question: 'Is it affiliated with CCP?', answer: toLexical('No. The Norns is a free, open-source, fan-made tool under the MIT license.'), order: 9, _status: 'published' },
      { question: 'Can I see the source code?', answer: toLexical('Yes. Source code and build guides are openly available.'), order: 10, _status: 'published' },
      { question: 'Which languages does it support?', answer: toLexical('English, Ukrainian, Spanish, German, Italian, French and Chinese (Simplified). Settings -> General switches the language.'), order: 11, _status: 'published' },
    ]

    for (const faq of faqs) {
      await payload.create({
        collection: 'faq',
        data: faq as any,
      })
    }
    console.log('✓ 11 FAQ Items seeded (published)')
  }

  // 7. Seed Site Settings
  await payload.updateGlobal({
    slug: 'site-settings',
    data: {
      heroBadge: 'THE NORNS 1.5.0',
      heroTitlePrefix: 'Fleet HUD for',
      heroTitlePhrases: [
        { text: 'EDENCOM krabbing.' },
        { text: 'Stormbringer fleets.' },
        { text: 'Superkrabbing DPS telemetry.' },
      ],
      heroTitle: 'Fleet HUD for <span class="accent-text">EDENCOM krabbing</span>.',
      heroSubtitle: "Real-time Vorton telemetry and a warp-to-warp anomaly timer. Passive: it reads the game's logs, sends no input and does no memory injection.",
      githubUrl: 'https://github.com/MadisonCatfish/the-norns',
      discordUrl: 'https://discord.gg',
      _status: 'published',
    } as any,
  })
  console.log('✓ Global Site Settings seeded (published)')

  // 8. Seed Footer
  await payload.updateGlobal({
    slug: 'footer',
    data: {
      tagline: toLexical('Dedicated telemetry companion for EVE Online EDENCOM & Smartbomb ratting fleets. Passive, read-only, zero injection.'),
      githubUrl: 'https://github.com/MadisonCatfish/the-norns',
      releasesUrl: 'https://github.com/MadisonCatfish/the-norns/releases',
      columns: [
        {
          title: 'Telemetry',
          links: [
            { label: 'Overview', url: '/#overview', newTab: false },
            { label: 'Doctrine', url: '/#capabilities', newTab: false },
            { label: 'Compliance', url: '/#pipeline', newTab: false },
            { label: 'FAQ', url: '/#faq', newTab: false },
          ],
        },
        {
          title: 'Engineering',
          links: [
            { label: 'Source & Build', url: '/source', newTab: false },
            { label: 'Roadmap', url: 'roadmap.html', newTab: false },
            { label: 'Changelog', url: 'https://github.com/MadisonCatfish/the-norns/releases', newTab: true },
          ],
        },
        {
          title: 'Distribution',
          links: [
            { label: 'Installer (.exe)', url: 'https://github.com/MadisonCatfish/the-norns/releases/download/v1.4.0/TheNorns-Setup-1.4.0.exe', newTab: false },
            { label: 'Portable (.zip)', url: 'https://github.com/MadisonCatfish/the-norns/releases/download/v1.4.0/TheNorns-1.4.0-portable.zip', newTab: false },
            { label: 'GitHub', url: 'https://github.com/MadisonCatfish/the-norns', newTab: true },
          ],
        },
        {
          title: 'Legal',
          links: [
            { label: 'EULA', url: 'eula.txt', newTab: false },
            { label: 'MIT License', url: '/source', newTab: false },
          ],
        },
      ],
      copyrightNotice: toLexical('© 2026 The Norns (ノルン). Independent open-source companion under the MIT License.'),
      ccpDisclaimer: toLexical('EVE related materials © 2014 CCP hf. All rights reserved. "EVE", "EVE Online", "CCP", and all related logos and images are trademarks or registered trademarks of CCP hf. The Norns is not affiliated with, endorsed or sponsored by CCP hf.'),
      _status: 'published',
    } as any,
  })
  console.log('✓ Global Footer seeded (published)')

  // 9. Seed Roadmap Items
  const existingRoadmap = await payload.find({
    collection: 'roadmap',
    limit: 1,
  })

  if (existingRoadmap.totalDocs === 0) {
    const seedPath = path.resolve(process.cwd(), 'src/roadmap_seed.json')
    if (fs.existsSync(seedPath)) {
      const roadmapItems = JSON.parse(fs.readFileSync(seedPath, 'utf-8'))
      for (const item of roadmapItems) {
        await payload.create({
          collection: 'roadmap',
          data: {
            ...item,
            itemStatus: item.itemStatus || item.status,
          } as any,
        })
      }
      console.log(`✓ ${roadmapItems.length} Roadmap items seeded (published)`)
    }
  }

  // 10. Seed Global Header
  await payload.updateGlobal({
    slug: 'header',
    data: {
      brandName: 'THE NORNS',
      brandKatakana: 'ノルン',
      logoUrl: '/assets/logo-64.png',
      links: [
        { label: 'Overview', url: '/#overview', sectionId: 'overview', newTab: false },
        { label: 'Doctrine', url: '/#capabilities', sectionId: 'capabilities', newTab: false },
        { label: 'Compliance', url: '/#pipeline', sectionId: 'pipeline', newTab: false },
        { label: 'Source & Build', url: '/source', sectionId: '', newTab: false },
        { label: 'Roadmap', url: '/roadmap', sectionId: '', newTab: false },
        { label: 'EULA', url: '/eula.txt', sectionId: '', newTab: false },
        { label: 'GitHub', url: 'https://github.com/MadisonCatfish/the-norns', sectionId: '', newTab: true },
      ],
      showCta: true,
      ctaLabel: '',
      ctaUrl: '',
      _status: 'published',
    } as any,
  })
  console.log('✓ Global Header seeded (published)')

  // 11. Seed Global SourcePage
  await payload.updateGlobal({
    slug: 'source-page',
    data: {
      heroBadge: 'OPEN SOURCE · MIT LICENSE · STRICT ZERO-INJECTION',
      heroTitle: 'Audit the source. Fly safe in nullsec.',
      heroSubtitle: toLexical('Full architectural transparency for fleet commanders and capsuleers. Verify that The Norns runs strictly read-only, never touches exefile.exe memory, and compiles into byte-for-byte verifiable binaries directly from GitHub.'),
      githubRepoUrl: 'https://github.com/MadisonCatfish/the-norns',
      securityTag: '[ 01 / CCP FAIR PLAY COMPLIANCE ]',
      securityTitle: 'Architected to stay out of the game client.',
      securityDesc: toLexical('Every architectural boundary in The Norns is designed to ensure zero interference with the game client, zero network leakage, and absolute peace of mind for multi-billion ISK setups.'),
      securityCards: [
        {
          pill: '[ I/O ISOLATION ]',
          status: '✓ READ-ONLY',
          title: 'Read-Only Gamelog Streaming',
          description: toLexical('The Norns reads solely from standard plain-text logs written by EVE Online in Documents\\EVE\\logs\\Gamelogs and OS window titles using non-locking FileShare.ReadWrite handles.'),
          codeCallout: 'new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)',
        },
        {
          pill: '[ PROCESS BARRIER ]',
          status: '✓ ZERO INJECTION',
          title: 'Zero Memory or Process Hooks',
          description: toLexical('The Norns never calls OpenProcess with VM access, never inspects or alters exefile.exe virtual memory, and injects zero DLLs. It is completely isolated in its own userland process.'),
          codeCallout: 'VirtualAllocEx / WriteProcessMemory / CreateRemoteThread: NOT LINKED',
        },
        {
          pill: '[ INPUT INTEGRITY ]',
          status: '✓ PASSIVE TELEMETRY',
          title: 'Zero Input Sent',
          description: toLexical("No simulated keystrokes and no clicks. The optional Carousel module (off by default) can activate a client window. The telemetry display is passive; the design follows CCP's 1-action-1-input guideline."),
          codeCallout: 'SendInput / keybd_event / mouse_event: NOT PRESENT',
        },
        {
          pill: '[ PRIVACY GUARANTEE ]',
          status: '✓ LOCAL FIRST',
          title: 'No Silent Telemetry or Beacons',
          description: toLexical('No accounts, no user analytics, no tracking beacons. The only outbound network call is the transparent, toggleable startup check against GitHub Releases API for software updates.'),
          codeCallout: 'api.github.com/repos/MadisonCatfish/the-norns/releases/latest (Toggleable)',
        },
      ],
      archTag: '[ 02 / CODEBASE ARCHITECTURE ]',
      archTitle: 'Clean, zero-dependency C# codebase.',
      archDesc: toLexical('No heavy web wrappers, no Electron bloat, no third-party package dependencies. Pure C# targeting native Windows graphics and non-blocking file streaming.'),
      archFrameTitle: 'the-norns / native / source-tree',
      archBadge: 'C# 7.3 · .NET 4.8',
      modules: [
        {
          moduleName: 'Log Ingestion',
          sourceFile: 'native/DpsGraph.cs',
          functionality: toLexical('Tails game logs non-destructively; parses damage hits, bounties, and fleet warp events (GameLogTail, GameLogParser).'),
        },
        {
          moduleName: 'Terminal Chassis',
          sourceFile: 'native/Body.cs',
          functionality: toLexical('Industrial OLED hardware chassis, double-buffered GDI+ rendering, mode switching, carousel window switcher.'),
        },
        {
          moduleName: 'Fleet Physics',
          sourceFile: 'native/Formula.cs',
          functionality: toLexical('Calculates Vorton bounce decay, frigate runner impedance, and interactive damped-spring hull ECG physics.'),
        },
        {
          moduleName: 'Localization & Config',
          sourceFile: 'native/Settings.cs',
          functionality: toLexical('6 native languages, profile serialization in %LOCALAPPDATA%, update check management.'),
        },
        {
          moduleName: 'Setup Installer',
          sourceFile: 'native/setup/Setup.cs',
          functionality: toLexical('Lightweight standalone installer with privacy switches and automated desktop/start menu integration.'),
        },
        {
          moduleName: 'Build Orchestration',
          sourceFile: 'native/build.ps1',
          functionality: toLexical('70-line native PowerShell build orchestrator invoking csc.exe with zero third-party packages.'),
        },
      ],
      buildTag: '[ 03 / REPRODUCIBLE BUILDS ]',
      buildTitle: 'Build your own binary.',
      buildDesc: toLexical('The Norns compiles using native Windows developer tools (.NET Framework 4.8 via Roslyn). No Node.js, Python, or external package managers required for compilation.'),
      buildTerminalTitle: 'Windows PowerShell · C:\\The Norns>',
      buildBadge: 'POWERSHELL 5.1+',
      buildSteps: [
        {
          comment: '# 1. Clone the repository',
          command: 'git clone https://github.com/MadisonCatfish/the-norns.git\ncd the-norns',
        },
        {
          comment: '# 2. Build the application binary (TheNorns.exe)',
          command: 'powershell -ExecutionPolicy Bypass -File native\\build.ps1 -Out bin',
        },
        {
          comment: '# 3. Package the setup installer and portable zip',
          command: 'powershell -ExecutionPolicy Bypass -File native\\build.ps1 -Out release -Setup',
        },
        {
          comment: '# 4. Run automated self-tests',
          command: 'bin\\TheNorns.exe --selftest-dps selftest_output',
        },
      ],
      licenseTag: '[ 04 / OPEN SOURCE LICENSE ]',
      licenseTitle: 'Perpetual open-source freedom.',
      licenseDesc: toLexical('Released under the permissive MIT License. You are free to inspect, modify, fork, and distribute.'),
      licenseName: 'MIT License',
      licenseStamp: '✓ VERIFIED PERMISSIVE',
      licenseText: `Copyright (c) 2026 The Norns contributors

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.`,
      _status: 'published',
    } as any,
  })
  console.log('✓ Global SourcePage seeded (published)')

  console.log('--- Seeding Complete! ---')
  process.exit(0)
}

seed().catch((err) => {
  console.error('Seed error:', err)
  process.exit(1)
})
