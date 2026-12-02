Kerbal Konstructs
=================

What is it?
-----------
Kerbal Konstructs add static objects to the different worlds of KSP. It contains some new gameplay elements like new air bases, air-races, landing guides and interactive objects like fuel stations.
The mod includes a set of assets, which can be used with the provided ingame editor to create new bases.

Kerbal Konstructs is a reimplementation of the popular KerbTown mod by Razchek. medsouz's original goal was to remain completely compatible with KerbTown asset packs while also providing optimizations that are not present in the original mod. The goal of this fork is to provide new features as well as optimisations without concern for KerbTown compatibility. This fork abandons KerbTown but I acknowledge and credit the contributions.


Dependencies
---
[Harmony for KSP](https://github.com/KSPModdingLibs/HarmonyKSP/) (Harmony 2, installed as GameData/000_Harmony)

Custom Pre-Launch Checks is part of Kerbal Konstructs now: the separate [CustomPreLaunchChecks](https://github.com/KSP-RO/CustomPreLaunchChecks/) mod is not needed anymore.
KK ships a small `GameData/CustomPreLaunchChecks/CustomPreLaunchChecks.dll` in its place, so mods built against it keep working.
New mods register their checks with `KerbalKonstructs.API.RegisterPreLaunchCheck`.


FAQ
---
What about AlphaAsh?

AlphaAsh has given us (the KSP-RO team) permission to continue development on Kerbal Konstructs and to redistribute the Kerbal Konstructs assets.

Old FAQ by AlphaAsh
---

Why not just contribute to KerbTown?

KerbTown is very dead. If the original authors of that mod choose to continue it, I may pursue merging this fork back in. I probably won't. This will just keep going on its merry way.

What about medsouz?

This is a fork of his work and I(AlphaAsh) consider medsouz a friend. His involvement with this fork and my relationship with him and our collaboration or the future of it isn't something you need to worry about.

Why should I use this instead of KerbTown?

You can use whatever you prefer.

However, asset packs for either mod won't necessarily work together seamlessly anymore as I am not remotely trying to maintain full compatibility with KerbTown.

License
-------
Kerbal Konstructs Plugin (when not stated otherwithe in the class-file)
The MIT License (MIT)

Copyright (c) 2015-2017 Matt "medsouz" Souza, Ashley "AlphaAsh" Hall, Christian "GER-Space" Bronk, Nikita "whale_2" Makeev, and the KSP-RO team.

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

Static Assets Artwork & Models
Copyright (c) 2014-2016, Ashley Hall and Alpha Strike Games
All rights reserved.

Redistribution and use in source and binary forms, without modification, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this list of conditions and the following disclaimer.
2. Redistributions in binary form must reproduce the above copyright notice, this list of conditions and the following disclaimer in the documentation and/or other materials provided with the distribution.
3. Neither the name of the copyright holder nor the names of its contributors may be used to endorse or promote products derived from this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

Addendum 1: You may modify the contents for personal use but may not re-distribute modified versions of the content without obtaining permission first. Contact Ashley Hall on the KSP forums, PMing the user AlphaAsh.

Addendum 2: This work may not be re-distributed, modified or un-modified in a 'mod pack'.

Addendum 3: If re-distributing, no financial or other form of profitable gain should be made from this work, directly or indirectly. No advertising of any sort may be included in the redistribution or at any point of redistribution.

Addendum 4: Contributions from collaborators may be licenced separately, except where such licence conflicts with this licence. Conflicts will be handled by the collaborators when they occur.
