// Copyright © 2026 Neil Colvin.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;

namespace LgSerial.Client;

/// <summary>Identifies an LG television control command or its acknowledgement.</summary>
public enum LgCommand
	{
	/// <summary>Power state.</summary>
	Power,
	/// <summary>Audio mute state.</summary>
	Mute,
	/// <summary>Absolute volume.</summary>
	Volume,
	/// <summary>Input selection.</summary>
	Input,
	/// <summary>Remote-control key press.</summary>
	RemoteKey
	}

/// <summary>Audio keys supported by the remote key command.</summary>
public enum LgAudioKey : byte
	{
	/// <summary>Increase volume.</summary>
	VolumeUp = 0x02,
	/// <summary>Decrease volume.</summary>
	VolumeDown = 0x03,
	/// <summary>Toggle mute.</summary>
	Mute = 0x09
	}

/// <summary>An acknowledgement received for a command addressed to the protocol instance's Set ID.</summary>
public readonly struct LgResponse
	{
	internal LgResponse (LgCommand command, bool accepted, byte value)
		{
		Command = command;
		Accepted = accepted;
		Value = value;
		}

	/// <summary>Gets the command identified by the acknowledgement.</summary>
	/// <value>The acknowledged command.</value>
	public LgCommand Command
		{
		get;
		}
	/// <summary>Gets whether the television returned an OK acknowledgement.</summary>
	/// <value>True when accepted, false for a negative acknowledgement.</value>
	public bool Accepted
		{
		get;
		}
	/// <summary>Gets the acknowledgement's raw value byte.</summary>
	/// <value>The hexadecimal data value decoded as a byte.</value>
	public byte Value
		{
		get;
		}
	}

/// <summary>Formats LG serial commands and incrementally decodes acknowledgements for one TV.</summary>
/// <remarks>Pass received text in order on a single receiving thread. The caller owns the serial transport and request timeouts.</remarks>
public sealed class LgSerialProtocol
	{
	private readonly StringBuilder _frame = new (12);
	private bool _discard;

	/// <summary>Creates a protocol instance for a television Set ID.</summary>
	/// <param name="setId">The Set ID, from 1 through 99.</param>
	/// <exception cref="ArgumentOutOfRangeException">The Set ID is outside the valid range.</exception>
	public LgSerialProtocol (int setId = 1)
		{
		if (setId is < 1 or > 99)
			throw new ArgumentOutOfRangeException (nameof (setId));
		SetId = setId;
		}

	/// <summary>Gets the configured television Set ID.</summary>
	/// <value>A Set ID between 1 and 99, inclusive.</value>
	public int SetId
		{
		get;
		}

	/// <summary>Formats a state query for a readable command.</summary>
	/// <param name="command">The command to query.</param>
	/// <returns>The ASCII command including its terminating carriage return.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The command cannot be queried or is unknown.</exception>
	public string Query (LgCommand command) => command == LgCommand.RemoteKey
		 ? throw new ArgumentOutOfRangeException (nameof (command))
		 : Format (command, 0xff);

	/// <summary>Formats a discrete power command.</summary>
	/// <param name="on">True for on, false for standby.</param>
	/// <returns>The ASCII command including its terminating carriage return.</returns>
	public string SetPower (bool on) => Format (LgCommand.Power, on ? 1 : 0);

	/// <summary>Formats a discrete mute command.</summary>
	/// <param name="muted">True to mute, false to unmute.</param>
	/// <returns>The ASCII command including its terminating carriage return.</returns>
	public string SetMute (bool muted) => Format (LgCommand.Mute, muted ? 0 : 1);

	/// <summary>Formats an audio remote-control key press.</summary>
	/// <param name="key">The supported audio key.</param>
	/// <returns>The ASCII command including its terminating carriage return.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The key is unsupported.</exception>
	public string PressAudioKey (LgAudioKey key)
		{
		if (key is not (LgAudioKey.VolumeUp or LgAudioKey.VolumeDown or LgAudioKey.Mute))
			throw new ArgumentOutOfRangeException (nameof (key));
		return Format (LgCommand.RemoteKey, (byte)key);
		}

	/// <summary>Formats an absolute volume command.</summary>
	/// <param name="level">The volume level, from 0 through 100.</param>
	/// <returns>The ASCII command including its terminating carriage return.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The volume is outside the valid range.</exception>
	public string SetVolume (int level)
		{
		if (level is < 0 or > 100)
			throw new ArgumentOutOfRangeException (nameof (level));
		return Format (LgCommand.Volume, level);
		}

	/// <summary>Formats an HDMI input selection command.</summary>
	/// <param name="input">The HDMI port, from 1 through 4.</param>
	/// <returns>The ASCII command including its terminating carriage return.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The HDMI port is outside the supported range.</exception>
	public string SelectHdmi (int input)
		{
		if (input is < 1 or > 4)
			throw new ArgumentOutOfRangeException (nameof (input));
		return Format (LgCommand.Input, 0x8f + input);
		}

	private string Format (LgCommand command, int value)
		{
		string code = command switch
			{
				LgCommand.Power => "ka",
				LgCommand.Mute => "ke",
				LgCommand.Volume => "kf",
				LgCommand.Input => "xb",
				LgCommand.RemoteKey => "mc",
				_ => throw new ArgumentOutOfRangeException (nameof (command))
				};
		return FormattableString.Invariant ($"{code} {SetId:x2} {value:x2}\r");
		}

	/// <summary>Consumes an ordered chunk of ASCII data from the television.</summary>
	/// <param name="data">The next received text chunk, possibly containing incomplete or multiple replies.</param>
	/// <returns>Completed acknowledgements for the instance's Set ID, in receiving order.</returns>
	public IReadOnlyList<LgResponse> Receive (string data)
		{
		var replies = new List<LgResponse> ();
		foreach (char character in data)
			{
			if (character == 'x')
				{
				if (!_discard && Parse (_frame.ToString (), out var reply))
					replies.Add (reply);
				_frame.Clear ();
				_discard = false;
				}
			else if (character is '\r' or '\n')
				{
				// Some sets echo the command line before acknowledging it.
				_frame.Clear ();
				_discard = false;
				}
			else if (!_discard)
				{
				if (_frame.Length == 32)
					_discard = true;
				else
					_frame.Append (character);
				}
			}
		return replies;
		}

	private bool Parse (string frame, out LgResponse reply)
		{
		reply = default;
		if (frame.Length != 9 || frame[1] != ' ' || frame[4] != ' ' ||
			 !int.TryParse (frame.Substring (2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int setId) || setId != SetId ||
			 !byte.TryParse (frame.Substring (7, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte value))
			return false;
		string status = frame.Substring (5, 2);
		if (status is not ("OK" or "NG"))
			return false;
		LgCommand? command = frame[0] switch
			{
				'a' => LgCommand.Power,
				'e' => LgCommand.Mute,
				'f' => LgCommand.Volume,
				'b' => LgCommand.Input,
				'c' => LgCommand.RemoteKey,
				_ => null
				};
		if (command == null)
			return false;
		reply = new LgResponse (command.Value, status == "OK", value);
		return true;
		}
	}