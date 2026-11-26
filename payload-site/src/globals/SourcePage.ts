import type { GlobalConfig } from 'payload'
import { SOURCE_EXTRA as X } from '../content/defaults'
import { list, seo, text } from './fields'
import { globalContentAccess } from '../access/roles'
import { bodyEditor } from './editors'
import { toLexical } from '../lib/lexical'

export const SourcePage: GlobalConfig = {
  slug: 'source-page',
  label: 'Source & Build Page',
  admin: {
    group: 'Pages',
    description: 'Text of the /source page. Live Preview shows the change before you publish.',
  },
  access: globalContentAccess,
  versions: {
    drafts: { autosave: { interval: 800 } },
    max: 30,
  },
  fields: [
    // 1. Hero
    {
      name: 'heroBadge',
      type: 'text',
      label: 'Hero Badge',
      defaultValue: 'SOURCE & BUILD',
    },
    {
      name: 'heroTitle',
      type: 'text',
      label: 'Hero Title',
      defaultValue: 'Read the code. Build it yourself.',
    },
    {
      name: 'heroSubtitle',
      type: 'richText',
      editor: bodyEditor,
      label: 'Hero Subtitle',
      defaultValue: toLexical('The Norns is open source under the MIT License: C# for Windows with no third-party packages. See what it does, build the exe on your own PC, or compare a download with the SHA-256 in the release notes.'),
    },
    {
      name: 'githubRepoUrl',
      type: 'text',
      label: 'GitHub Repository URL',
      defaultValue: 'https://github.com/MadisonCatfish/the-norns',
    },
    {
      type: 'collapsible',
      label: 'Hero CTA Buttons (Call to Action)',
      admin: {
        initCollapsed: false,
      },
      fields: [
        // Button 1: Primary (GitHub)
        {
          type: 'row',
          fields: [
            {
              name: 'heroPrimaryShow',
              type: 'checkbox',
              label: 'Show Button 1 (GitHub)',
              defaultValue: true,
              admin: { width: '25%' },
            },
            {
              name: 'heroPrimaryLabel',
              type: 'text',
              label: 'Button 1 Text',
              defaultValue: 'GitHub repository',
              admin: { width: '35%' },
            },
            {
              name: 'heroPrimaryUrl',
              type: 'text',
              label: 'Button 1 Custom URL (leave empty for GitHub repo URL)',
              admin: { width: '40%' },
            },
          ],
        },
        // Button 2: Secondary (Installer)
        {
          type: 'row',
          fields: [
            {
              name: 'heroSecondaryShow',
              type: 'checkbox',
              label: 'Show Button 2 (Installer)',
              defaultValue: true,
              admin: { width: '25%' },
            },
            {
              name: 'heroSecondaryLabel',
              type: 'text',
              label: 'Button 2 Text (use {version} for current version)',
              defaultValue: 'Download {version}',
              admin: { width: '35%' },
            },
            {
              name: 'heroSecondaryUrl',
              type: 'text',
              label: 'Button 2 Custom URL (leave empty for auto latest .exe release)',
              admin: { width: '40%' },
            },
          ],
        },
        // Button 3: Tertiary (Architecture / Anchor)
        {
          type: 'row',
          fields: [
            {
              name: 'heroTertiaryShow',
              type: 'checkbox',
              label: 'Show Button 3 (Architecture / Anchor)',
              defaultValue: false,
              admin: { width: '25%' },
            },
            {
              name: 'heroTertiaryLabel',
              type: 'text',
              label: 'Button 3 Text',
              defaultValue: 'Review Architecture',
              admin: { width: '35%' },
            },
            {
              name: 'heroTertiaryUrl',
              type: 'text',
              label: 'Button 3 URL',
              defaultValue: '#compliance',
              admin: { width: '40%' },
            },
          ],
        },
      ],
    },

    // 2. Security Section
    {
      name: 'securityTag',
      type: 'text',
      label: 'Security Section Tag',
      defaultValue: '01 · WHAT IT DOES AND DOES NOT DO',
    },
    {
      name: 'securityTitle',
      type: 'text',
      label: 'Security Section Title',
      defaultValue: 'Passive by design. Every line can be checked.',
    },
    {
      name: 'securityDesc',
      type: 'richText',
      editor: bodyEditor,
      label: 'Security Section Description',
      defaultValue: toLexical('Each claim below is checked against the code.'),
    },
    {
      name: 'securityCards',
      type: 'array',
      label: 'Security & Fair Play Cards',
      labels: {
        singular: 'Card',
        plural: 'Cards',
      },
      fields: [
        {
          type: 'row',
          fields: [
            {
              name: 'pill',
              type: 'text',
              label: 'Badge Pill (e.g. [ I/O ISOLATION ])',
              required: true,
              admin: { width: '50%' },
            },
            {
              name: 'status',
              type: 'text',
              label: 'Status Check (e.g. READ-ONLY)',
              required: true,
              admin: { width: '50%' },
            },
          ],
        },
        {
          name: 'title',
          type: 'text',
          label: 'Card Heading',
          required: true,
        },
        {
          name: 'description',
          type: 'richText',
          editor: bodyEditor,
          label: 'Card Description',
          required: true,
        },
        {
          name: 'codeCallout',
          type: 'text',
          label: 'Code Callout / Verification Proof',
        },
      ],
    },

    // 3. Codebase Architecture
    {
      name: 'archTag',
      type: 'text',
      label: 'Architecture Tag',
      defaultValue: '02 · CODE',
    },
    {
      name: 'archTitle',
      type: 'text',
      label: 'Architecture Title',
      defaultValue: 'One small C# codebase. No packages.',
    },
    {
      name: 'archDesc',
      type: 'richText',
      editor: bodyEditor,
      label: 'Architecture Description',
      defaultValue: toLexical('C# 7.3 on .NET Framework 4.8, built with the Roslyn compiler. The only references are .NET Framework assemblies.'),
    },
    {
      type: 'row',
      fields: [
        {
          name: 'archFrameTitle',
          type: 'text',
          label: 'Window Bar Title',
          defaultValue: 'the-norns / native',
          admin: { width: '50%' },
        },
        {
          name: 'archBadge',
          type: 'text',
          label: 'Frame Badge',
          defaultValue: 'C# 7.3 · .NET 4.8',
          admin: { width: '50%' },
        },
      ],
    },
    {
      name: 'modules',
      type: 'array',
      label: 'Source Modules Table',
      labels: {
        singular: 'Module',
        plural: 'Modules',
      },
      fields: [
        {
          type: 'row',
          fields: [
            {
              name: 'moduleName',
              type: 'text',
              label: 'Module Name',
              required: true,
              admin: { width: '35%' },
            },
            {
              name: 'sourceFile',
              type: 'text',
              label: 'Source File Path',
              required: true,
              admin: { width: '35%' },
            },
          ],
        },
        {
          name: 'functionality',
          type: 'richText',
          editor: bodyEditor,
          label: 'Core Functionality Description',
          required: true,
        },
      ],
    },

    // 4. Reproducible Builds
    {
      name: 'buildTag',
      type: 'text',
      label: 'Build Section Tag',
      defaultValue: '03 · BUILD IT YOURSELF',
    },
    {
      name: 'buildTitle',
      type: 'text',
      label: 'Build Section Title',
      defaultValue: 'Your own exe in two commands.',
    },
    {
      name: 'buildDesc',
      type: 'richText',
      editor: bodyEditor,
      label: 'Build Section Description',
      defaultValue: toLexical('Windows 10 or 11, .NET Framework 4.8, Visual Studio Build Tools (Roslyn csc.exe), PowerShell 5.1 or later. No Node.js, Python or package manager.'),
    },
    {
      type: 'row',
      fields: [
        {
          name: 'buildTerminalTitle',
          type: 'text',
          label: 'Terminal Title',
          defaultValue: 'BUILD',
          admin: { width: '50%' },
        },
        {
          name: 'buildBadge',
          type: 'text',
          label: 'Terminal Badge',
          defaultValue: 'POWERSHELL 5.1+',
          admin: { width: '50%' },
        },
      ],
    },
    {
      name: 'buildSteps',
      type: 'array',
      label: 'Build Terminal Steps',
      labels: {
        singular: 'Step',
        plural: 'Steps',
      },
      fields: [
        {
          name: 'comment',
          type: 'text',
          label: 'Comment / Step Header (e.g. "# 1. Clone the repository")',
          required: true,
        },
        {
          name: 'command',
          type: 'textarea',
          label: 'Terminal Command',
          required: true,
        },
      ],
    },

    list('requirements', 'Requirements list (beside the terminals)', X.requirements, 'Requirement'),
    {
      type: 'collapsible',
      label: 'Terminal: check a download',
      fields: [
        text('checkTitle', 'Terminal title', X.checkTitle),
        text('checkComment', 'Comment line', X.checkComment),
        text('checkCommand', 'Command ({version} = latest version)', X.checkCommand),
      ],
    },

    // 5. MIT License
    {
      name: 'licenseTag',
      type: 'text',
      label: 'License Section Tag',
      defaultValue: '04 · LICENSE',
    },
    {
      name: 'licenseTitle',
      type: 'text',
      label: 'License Section Title',
      defaultValue: 'MIT License.',
    },
    {
      name: 'licenseDesc',
      type: 'richText',
      editor: bodyEditor,
      label: 'License Section Description',
      defaultValue: toLexical('Use, read, change, fork and share it, also in your own tools. Keep the copyright notice. The software comes with no warranty.'),
    },
    {
      type: 'row',
      fields: [
        {
          name: 'licenseName',
          type: 'text',
          label: 'License Name',
          defaultValue: 'MIT License',
          admin: { width: '50%' },
        },
        {
          name: 'licenseStamp',
          type: 'text',
          label: 'Verification Stamp',
          defaultValue: 'MIT',
          admin: { width: '50%' },
        },
      ],
    },
    {
      name: 'licenseText',
      type: 'textarea',
      label: 'Full License Legal Text',
      defaultValue: `MIT License

Copyright (c) 2026 The Norns contributors

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.`,
    },
    seo(X.seo),
  ],
}
