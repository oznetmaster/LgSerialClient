// Copyright © 2026 Neil Colvin.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using LgSerial.Client;

using NUnit.Framework;

namespace LgSerialClient.Tests;

public sealed class ProtocolTests
	{
	[Test]
	public void PowerAndAudioCommandsUseTheConfiguredSetId ()
		{
		var protocol = new LgSerialProtocol (23);
		Assert.That (protocol.Query (LgCommand.Power), Is.EqualTo ("ka 17 ff\r"));
		Assert.That (protocol.SetPower (true), Is.EqualTo ("ka 17 01\r"));
		Assert.That (protocol.SetPower (false), Is.EqualTo ("ka 17 00\r"));
		Assert.That (protocol.SetMute (true), Is.EqualTo ("ke 17 00\r"));
		Assert.That (protocol.SetMute (false), Is.EqualTo ("ke 17 01\r"));
		Assert.That (protocol.PressAudioKey (LgAudioKey.VolumeUp), Is.EqualTo ("mc 17 02\r"));
		Assert.That (protocol.PressAudioKey (LgAudioKey.VolumeDown), Is.EqualTo ("mc 17 03\r"));
		Assert.That (protocol.PressAudioKey (LgAudioKey.Mute), Is.EqualTo ("mc 17 09\r"));
		}

	[TestCase (1, "xb 01 90\r")]
	[TestCase (4, "xb 01 93\r")]
	public void HdmiSelection (int port, string expected) => Assert.That (new LgSerialProtocol ().SelectHdmi (port), Is.EqualTo (expected));

	[TestCase (0, "kf 01 00\r")]
	[TestCase (100, "kf 01 64\r")]
	public void Volume (int level, string expected) => Assert.That (new LgSerialProtocol ().SetVolume (level), Is.EqualTo (expected));

	[Test]
	public void InvalidArgumentsAreRejected ()
		{
		var protocol = new LgSerialProtocol ();
		Assert.Throws<ArgumentOutOfRangeException> (() => new LgSerialProtocol (0));
		Assert.Throws<ArgumentOutOfRangeException> (() => new LgSerialProtocol (100));
		Assert.Throws<ArgumentOutOfRangeException> (() => protocol.SetVolume (-1));
		Assert.Throws<ArgumentOutOfRangeException> (() => protocol.SetVolume (101));
		Assert.Throws<ArgumentOutOfRangeException> (() => protocol.SelectHdmi (0));
		Assert.Throws<ArgumentOutOfRangeException> (() => protocol.SelectHdmi (5));
		Assert.Throws<ArgumentOutOfRangeException> (() => protocol.Query (LgCommand.RemoteKey));
		Assert.Throws<ArgumentOutOfRangeException> (() => protocol.PressAudioKey ((LgAudioKey)0));
		}

	[Test]
	public void FragmentedAndCombinedRepliesAreDecodedInOrder ()
		{
		var protocol = new LgSerialProtocol ();
		Assert.That (protocol.Receive ("ka 01 ff\ra 01 O"), Is.Empty);
		var replies = protocol.Receive ("K01xb 01 OK92xf 01 OK37xe 01 OK00x");
		Assert.That (replies.Select (r => r.Command), Is.EqualTo (new[] { LgCommand.Power, LgCommand.Input, LgCommand.Volume, LgCommand.Mute }));
		Assert.That (replies.Select (r => r.Value), Is.EqualTo (new byte[] { 1, 0x92, 0x37, 0 }));
		Assert.That (replies.All (r => r.Accepted), Is.True);
		}

	[Test]
	public void InstancesFilterSetIdsAndKeepIndependentPartialFrames ()
		{
		var first = new LgSerialProtocol ();
		var second = new LgSerialProtocol (23);
		Assert.That (first.Receive ("a 01 O"), Is.Empty);
		Assert.That (second.Receive ("a 17 OK01x").Single ().Value, Is.EqualTo (1));
		Assert.That (first.Receive ("K00x").Single ().Value, Is.Zero);
		Assert.That (first.Receive ("a 17 OK01x"), Is.Empty);
		}

	[Test]
	public void NegativeAcknowledgementAndRemoteKeyAreDistinctFromStateFeedback ()
		{
		var protocol = new LgSerialProtocol ();
		Assert.That (protocol.Receive ("a 01 NG01x").Single ().Accepted, Is.False);
		Assert.That (protocol.Receive ("c 01 OK09x").Single ().Command, Is.EqualTo (LgCommand.RemoteKey));
		}

	[Test]
	public void ParserRecoversFromMalformedAndOverlongFrames ()
		{
		var protocol = new LgSerialProtocol ();
		Assert.That (protocol.Receive ("a 01 XX01xa 01 OKZZx"), Is.Empty);
		Assert.That (protocol.Receive (new string ('z', 100) + "xa 01 OK00x").Single ().Value, Is.Zero);
		}
	}